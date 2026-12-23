// Path: FarosAPI.WebApi/API/Menu/NavigationController.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.MultiTenancy;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Services.Menu;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FarosAPI.WebApi.API.Menu
{
    [ApiController]
    [Authorize]
    [Route("api")]
    public class NavigationController : ControllerBase
    {
        private const string MainLayoutKey = "left-main";
        private static readonly Regex CustomGroupKeyRegex = new(@"^grp_[a-zA-Z0-9_-]{1,70}$", RegexOptions.Compiled);
        private static readonly Regex IconKeyRegex = new(@"^[a-z0-9-]{1,40}$", RegexOptions.Compiled);

        private readonly INonSecuredObjectSpaceFactory _objectSpaceFactory;
        private readonly ITenantProvider _tenantProvider;
        private readonly IConfiguration _configuration;
        private readonly ILogger<NavigationController> _logger;

        public NavigationController(
            INonSecuredObjectSpaceFactory objectSpaceFactory,
            ITenantProvider tenantProvider,
            IConfiguration configuration,
            ILogger<NavigationController> logger)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _tenantProvider = tenantProvider;
            _configuration = configuration;
            _logger = logger;
        }

        private sealed class StoredLayoutDocument
        {
            public List<StoredLayoutItem> Items { get; set; } = new();
        }

        private sealed class StoredLayoutItem
        {
            public string Key { get; set; }
            public string ParentKey { get; set; }
            public int SortOrder { get; set; }
            public string CustomLabel { get; set; }
            public bool IsHidden { get; set; }
            public bool IsCustomGroup { get; set; }
            public string IconKey { get; set; }
        }

        private static bool IsAdminRole(PermissionPolicyRole r) =>
            r != null && (
                r.IsAdministrative ||
                string.Equals(r.Name, "Administrators", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r.Name, "Admin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r.Name, "TenantAdmin", StringComparison.OrdinalIgnoreCase));

        private Guid? GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(claim, out var id) ? id : null;
        }

        private bool TryAuthorizeTenantUser(
            out Guid tenantId,
            out Guid userId,
            out string userName,
            out bool isTenantAdmin,
            out ActionResult errorResult)
        {
            tenantId = Guid.Empty;
            userId = Guid.Empty;
            userName = null;
            isTenantAdmin = false;
            errorResult = null;

            if (_tenantProvider?.TenantId.HasValue != true)
            {
                errorResult = StatusCode(StatusCodes.Status403Forbidden, new
                {
                    Code = "TENANT_CONTEXT_REQUIRED",
                    Message = "Bu işlem yalnızca firma (tenant) oturumu ile yapılabilir."
                });
                return false;
            }

            var currentId = GetCurrentUserId();
            if (!currentId.HasValue)
            {
                errorResult = Unauthorized();
                return false;
            }

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<ApplicationUser>();
            var user = os.GetObjectByKey<ApplicationUser>(currentId.Value);
            if (user == null || !user.IsActive)
            {
                errorResult = StatusCode(StatusCodes.Status403Forbidden, new
                {
                    Code = "USER_INACTIVE",
                    Message = "Aktif bir kullanıcı hesabı bulunamadı."
                });
                return false;
            }

            tenantId = _tenantProvider.TenantId.Value;
            userId = user.Oid;
            userName = user.UserName;
            isTenantAdmin = user.Roles.Any(IsAdminRole);
            return true;
        }

        private bool TryAuthorizeTenantAdmin(
            out Guid tenantId,
            out string userName,
            out ActionResult errorResult)
        {
            if (!TryAuthorizeTenantUser(out tenantId, out _, out userName, out var isAdmin, out errorResult))
                return false;

            if (!isAdmin)
            {
                errorResult = StatusCode(StatusCodes.Status403Forbidden, new
                {
                    Code = "TENANT_ADMIN_REQUIRED",
                    Message = "Bu işlem yalnızca Tenant Admin hesabı ile yapılabilir."
                });
                return false;
            }

            return true;
        }

        // ---------------- AKTİF KULLANICI NAVİGASYONU ----------------

        [HttpGet("me/navigation")]
        public ActionResult<NavigationResponseDto> GetMyNavigation()
        {
            if (!TryAuthorizeTenantUser(out var tenantId, out _, out _, out var isAdmin, out var err))
                return err;

            var catalog = HostMenuCatalogService.LoadTenantCatalog(_configuration, tenantId);
            var layoutRow = LoadLayoutRow(out var storedDoc);

            var editorState = BuildEditorState(catalog, layoutRow, storedDoc);
            var mainMenu = FilterTreeForUser(editorState.MenuItems, editorState.PinnedFooterItem, isAdmin);
            var settingsMenu = BuildSettingsAccordion(catalog.AllowedMenuItems, isAdmin);

            return Ok(new NavigationResponseDto
            {
                CatalogSource = catalog.CatalogSource,
                LayoutVersion = layoutRow?.Version ?? 0,
                IsTenantAdmin = isAdmin,
                TenantName = catalog.TenantName,
                MainMenu = mainMenu,
                SettingsMenu = settingsMenu
            });
        }

        // ---------------- SOL MENÜ DÜZENLEYİCİ (TENANT ADMIN) ----------------

        [HttpGet("settings/left-menu")]
        public ActionResult<LeftMenuEditorDto> GetLeftMenuEditor()
        {
            if (!TryAuthorizeTenantAdmin(out var tenantId, out _, out var err))
                return err;

            var catalog = HostMenuCatalogService.LoadTenantCatalog(_configuration, tenantId);
            var layoutRow = LoadLayoutRow(out var storedDoc);

            return Ok(BuildEditorState(catalog, layoutRow, storedDoc));
        }

        [HttpPut("settings/left-menu")]
        public ActionResult<LeftMenuEditorDto> SaveLeftMenu([FromBody] SaveLeftMenuRequest req)
        {
            if (!TryAuthorizeTenantAdmin(out var tenantId, out var userName, out var err))
                return err;

            if (req == null || req.Items == null)
                return BadRequest(new { Code = "INVALID_PAYLOAD", Message = "Items listesi zorunludur." });

            var catalog = HostMenuCatalogService.LoadTenantCatalog(_configuration, tenantId);
            var mainCatalogByKey = catalog.AllowedMenuItems
                .Where(i => i.MenuArea == "main")
                .ToDictionary(i => i.Key, StringComparer.OrdinalIgnoreCase);

            // Doğrulama 1: Tekil anahtarlar ve öğe geçerliliği
            var sanitized = new List<StoredLayoutItem>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var groupKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var input in req.Items)
            {
                if (input == null || string.IsNullOrWhiteSpace(input.Key))
                    return BadRequest(new { Code = "INVALID_MENU_KEY", Message = "Menü öğesi Key değeri boş olamaz." });

                var key = input.Key.Trim();
                if (!seenKeys.Add(key))
                    return BadRequest(new { Code = "DUPLICATE_MENU_KEY", Message = $"Aynı menü öğesi birden fazla kez gönderildi: '{key}'." });

                var parentKey = string.IsNullOrWhiteSpace(input.ParentKey) ? null : input.ParentKey.Trim();
                var label = string.IsNullOrWhiteSpace(input.CustomLabel) ? null : input.CustomLabel.Trim();
                if (label != null && label.Length > 80)
                    return BadRequest(new { Code = "LABEL_TOO_LONG", Message = $"Özel başlık en fazla 80 karakter olabilir: '{key}'." });

                if (input.IsCustomGroup)
                {
                    if (!CustomGroupKeyRegex.IsMatch(key))
                    {
                        return BadRequest(new
                        {
                            Code = "INVALID_GROUP_KEY",
                            Message = $"Özel grup anahtarı 'grp_' ile başlamalı ve yalnızca harf, rakam, '_' veya '-' içermelidir: '{key}'."
                        });
                    }

                    if (label == null)
                        return BadRequest(new { Code = "GROUP_LABEL_REQUIRED", Message = $"Özel grup başlığı zorunludur: '{key}'." });

                    if (parentKey != null)
                        return BadRequest(new { Code = "INVALID_MENU_DEPTH", Message = "Özel gruplar başka bir grubun içine taşınamaz (en fazla 1 alt kırılım)." });

                    var iconKey = !string.IsNullOrWhiteSpace(input.IconKey) && IconKeyRegex.IsMatch(input.IconKey.Trim().ToLowerInvariant())
                        ? input.IconKey.Trim().ToLowerInvariant()
                        : "folder";

                    groupKeys.Add(key);
                    sanitized.Add(new StoredLayoutItem
                    {
                        Key = key,
                        ParentKey = null,
                        SortOrder = input.SortOrder,
                        CustomLabel = label,
                        IsHidden = input.IsHidden,
                        IsCustomGroup = true,
                        IconKey = iconKey
                    });
                }
                else
                {
                    if (!mainCatalogByKey.TryGetValue(key, out var catItem))
                    {
                        return BadRequest(new
                        {
                            Code = "INVALID_MENU_KEY",
                            Message = $"Bu öğe aktif sol menü kataloğunda bulunamadı veya firmanızın paketinde yok: '{key}'."
                        });
                    }

                    if (catItem.IsPinned || string.Equals(catItem.Key, "settings", StringComparison.OrdinalIgnoreCase))
                    {
                        if (input.IsHidden || parentKey != null)
                        {
                            return BadRequest(new
                            {
                                Code = "SYSTEM_ITEM_LOCKED",
                                Message = $"'{catItem.Title}' sabit sistem öğesidir; gizlenemez veya alt gruba taşınamaz."
                            });
                        }

                        // Sabit öğe her zaman en altta saklanır.
                        sanitized.Add(new StoredLayoutItem
                        {
                            Key = catItem.Key,
                            ParentKey = null,
                            SortOrder = 9999,
                            CustomLabel = label,
                            IsHidden = false,
                            IsCustomGroup = false,
                            IconKey = null
                        });
                        continue;
                    }

                    if (catItem.IsSystem && input.IsHidden)
                    {
                        return BadRequest(new
                        {
                            Code = "SYSTEM_ITEM_LOCKED",
                            Message = $"'{catItem.Title}' sistem öğesi gizlenemez."
                        });
                    }

                    if (catItem.ItemKind == "group")
                    {
                        if (parentKey != null)
                            return BadRequest(new { Code = "INVALID_MENU_DEPTH", Message = "Gruplar başka bir grubun içine taşınamaz." });
                        groupKeys.Add(catItem.Key);
                    }

                    sanitized.Add(new StoredLayoutItem
                    {
                        Key = catItem.Key,
                        ParentKey = parentKey,
                        SortOrder = input.SortOrder,
                        CustomLabel = label,
                        IsHidden = input.IsHidden,
                        IsCustomGroup = false,
                        IconKey = null
                    });
                }
            }

            // Doğrulama 2: ParentKey geçerliliği, derinlik (max 1) ve gizli grup altında görünür çocuk engeli
            var sanitizedByKey = sanitized.ToDictionary(x => x.Key, StringComparer.OrdinalIgnoreCase);
            foreach (var item in sanitized)
            {
                if (string.IsNullOrWhiteSpace(item.ParentKey)) continue;

                if (string.Equals(item.Key, item.ParentKey, StringComparison.OrdinalIgnoreCase))
                    return BadRequest(new { Code = "INVALID_PARENT_GROUP", Message = $"Öğe kendisinin alt öğesi olamaz: '{item.Key}'." });

                if (!groupKeys.Contains(item.ParentKey) || !sanitizedByKey.TryGetValue(item.ParentKey, out var parentItem))
                    return BadRequest(new { Code = "INVALID_PARENT_GROUP", Message = $"Geçersiz üst grup anahtarı: '{item.ParentKey}'." });

                if (!item.IsHidden && parentItem.IsHidden)
                {
                    return BadRequest(new
                    {
                        Code = "HIDDEN_GROUP_HAS_CHILDREN",
                        Message = $"Gizli grup ('{parentItem.CustomLabel ?? parentItem.Key}') altında görünür öğe bırakılamaz. Önce içindeki öğeleri dışarı taşıyın."
                    });
                }
            }

            // Sıra numaralarını temiz aralıklarla sabitle
            var normalizedItems = sanitized
                .OrderBy(i => i.ParentKey ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.SortOrder)
                .ToList();

            foreach (var grp in normalizedItems.GroupBy(i => i.ParentKey ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                int seq = 10;
                foreach (var entry in grp)
                {
                    if (mainCatalogByKey.TryGetValue(entry.Key, out var ci) && ci.IsPinned)
                    {
                        entry.SortOrder = 9999;
                        continue;
                    }
                    entry.SortOrder = seq;
                    seq += 10;
                }
            }

            var docToSave = new StoredLayoutDocument { Items = normalizedItems };
            var serialized = JsonSerializer.Serialize(docToSave);

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<TenantMenuLayout>();
            var row = os.GetObjectsQuery<TenantMenuLayout>()
                .ToList()
                .FirstOrDefault(x => string.Equals(x.LayoutKey, MainLayoutKey, StringComparison.OrdinalIgnoreCase));

            if (row != null && req.ExpectedVersion.HasValue && row.Version != req.ExpectedVersion.Value)
            {
                return Conflict(new
                {
                    Code = "LAYOUT_VERSION_CONFLICT",
                    CurrentVersion = row.Version,
                    Message = "Sol menü başka bir sekme veya kullanıcı tarafından güncellendi. Sayfayı yenileyip tekrar deneyin."
                });
            }

            if (row == null)
            {
                row = os.CreateObject<TenantMenuLayout>();
                row.LayoutKey = MainLayoutKey;
                row.Version = 1;
            }
            else
            {
                row.Version++;
            }

            row.LayoutJson = serialized;
            row.UpdatedUtc = DateTime.UtcNow;
            row.UpdatedByUserName = userName;
            os.CommitChanges();

            return Ok(BuildEditorState(catalog, row, docToSave));
        }

        [HttpPost("settings/left-menu/reset")]
        public ActionResult<LeftMenuEditorDto> ResetLeftMenu()
        {
            if (!TryAuthorizeTenantAdmin(out var tenantId, out var userName, out var err))
                return err;

            var catalog = HostMenuCatalogService.LoadTenantCatalog(_configuration, tenantId);

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<TenantMenuLayout>();
            var row = os.GetObjectsQuery<TenantMenuLayout>()
                .ToList()
                .FirstOrDefault(x => string.Equals(x.LayoutKey, MainLayoutKey, StringComparison.OrdinalIgnoreCase));

            if (row != null)
            {
                row.LayoutJson = null;
                row.Version++;
                row.UpdatedUtc = DateTime.UtcNow;
                row.UpdatedByUserName = userName;
                os.CommitChanges();
            }

            return Ok(BuildEditorState(catalog, row, new StoredLayoutDocument()));
        }

        // ---------------- ABONE OLUNAN MODÜLLER (SALT OKUNUR) ----------------

        [HttpGet("settings/modules")]
        public ActionResult<List<TenantSubscribedModuleDto>> GetSubscribedModules([FromQuery] bool includeAvailable = false)
        {
            if (!TryAuthorizeTenantAdmin(out var tenantId, out _, out var err))
                return err;

            var catalog = HostMenuCatalogService.LoadTenantCatalog(_configuration, tenantId);
            var list = catalog.Modules
                .Where(m => includeAvailable || m.IsSubscribed)
                .Select(m => new TenantSubscribedModuleDto
                {
                    Code = m.Code,
                    Name = m.Name,
                    IsCore = m.IsCore,
                    IsActive = m.IsActive,
                    IsSubscribed = m.IsSubscribed,
                    MenuItemCount = m.MenuItemCount
                })
                .ToList();

            return Ok(list);
        }

        // ---------------- YARDIMCI METOTLAR ----------------

        private TenantMenuLayout LoadLayoutRow(out StoredLayoutDocument storedDoc)
        {
            storedDoc = new StoredLayoutDocument();

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<TenantMenuLayout>();
            var row = os.GetObjectsQuery<TenantMenuLayout>()
                .ToList()
                .FirstOrDefault(x => string.Equals(x.LayoutKey, MainLayoutKey, StringComparison.OrdinalIgnoreCase));

            if (row != null && !string.IsNullOrWhiteSpace(row.LayoutJson))
            {
                try
                {
                    storedDoc = JsonSerializer.Deserialize<StoredLayoutDocument>(
                        row.LayoutJson,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                        ?? new StoredLayoutDocument();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "TenantMenuLayout JSON çözümlenemedi, varsayılan menüye dönüldü.");
                    storedDoc = new StoredLayoutDocument();
                }
            }

            return row;
        }

        private static LeftMenuEditorDto BuildEditorState(
            TenantCatalogSnapshot catalog,
            TenantMenuLayout layoutRow,
            StoredLayoutDocument storedDoc)
        {
            bool hasSavedLayout = storedDoc?.Items != null && storedDoc.Items.Count > 0;
            var savedByKey = (storedDoc?.Items ?? new List<StoredLayoutItem>())
                .Where(x => !string.IsNullOrWhiteSpace(x.Key))
                .GroupBy(x => x.Key.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var mainCatalog = catalog.AllowedMenuItems
                .Where(i => i.MenuArea == "main")
                .OrderBy(i => i.SortOrder)
                .ToList();

            // Pinned footer (settings) her zaman en altta sabitlenir.
            var pinnedCat = mainCatalog.FirstOrDefault(i => i.IsPinned || string.Equals(i.Key, "settings", StringComparison.OrdinalIgnoreCase));
            NavigationNodeDto pinnedFooter = null;
            if (pinnedCat != null)
            {
                savedByKey.TryGetValue(pinnedCat.Key, out var pinnedSaved);
                pinnedFooter = new NavigationNodeDto
                {
                    Key = pinnedCat.Key,
                    Title = !string.IsNullOrWhiteSpace(pinnedSaved?.CustomLabel) ? pinnedSaved.CustomLabel.Trim() : pinnedCat.Title,
                    DefaultTitle = pinnedCat.Title,
                    RouteKey = pinnedCat.RouteKey,
                    IconKey = pinnedCat.IconKey,
                    ItemKind = "item",
                    ParentKey = null,
                    SortOrder = 9999,
                    IsPinned = true,
                    IsSystem = true,
                    ModuleCode = pinnedCat.ModuleCode,
                    RequiredScope = pinnedCat.RequiredScope
                };
            }

            var availableItems = new List<NavigationNodeDto>();
            var visibleFlatNodes = new List<NavigationNodeDto>();

            // 1) Katalogdaki ana menü öğeleri (pinned hariç)
            foreach (var cat in mainCatalog)
            {
                if (pinnedCat != null && string.Equals(cat.Key, pinnedCat.Key, StringComparison.OrdinalIgnoreCase))
                    continue;

                bool inSaved = savedByKey.TryGetValue(cat.Key, out var saved);
                bool isHidden = inSaved && saved.IsHidden && !cat.IsSystem;

                var node = new NavigationNodeDto
                {
                    Key = cat.Key,
                    Title = !string.IsNullOrWhiteSpace(saved?.CustomLabel) ? saved.CustomLabel.Trim() : cat.Title,
                    DefaultTitle = cat.Title,
                    RouteKey = cat.RouteKey,
                    IconKey = cat.IconKey,
                    ItemKind = cat.ItemKind,
                    ParentKey = inSaved ? (string.IsNullOrWhiteSpace(saved.ParentKey) ? null : saved.ParentKey.Trim()) : cat.ParentKey,
                    SortOrder = inSaved ? saved.SortOrder : (hasSavedLayout ? 5000 + cat.SortOrder : cat.SortOrder),
                    IsPinned = false,
                    IsSystem = cat.IsSystem,
                    IsCustomGroup = false,
                    IsNewFromCatalog = hasSavedLayout && !inSaved,
                    ModuleCode = cat.ModuleCode,
                    RequiredScope = cat.RequiredScope
                };

                if (isHidden)
                {
                    node.ParentKey = null;
                    availableItems.Add(node);
                }
                else
                {
                    visibleFlatNodes.Add(node);
                }
            }

            // 2) Tenant Admin'in eklediği özel gruplar
            foreach (var saved in savedByKey.Values.Where(x => x.IsCustomGroup))
            {
                var grpNode = new NavigationNodeDto
                {
                    Key = saved.Key.Trim(),
                    Title = string.IsNullOrWhiteSpace(saved.CustomLabel) ? saved.Key.Trim() : saved.CustomLabel.Trim(),
                    DefaultTitle = string.IsNullOrWhiteSpace(saved.CustomLabel) ? saved.Key.Trim() : saved.CustomLabel.Trim(),
                    RouteKey = null,
                    IconKey = string.IsNullOrWhiteSpace(saved.IconKey) ? "folder" : saved.IconKey.Trim(),
                    ItemKind = "group",
                    ParentKey = null,
                    SortOrder = saved.SortOrder,
                    IsPinned = false,
                    IsSystem = false,
                    IsCustomGroup = true,
                    ModuleCode = null,
                    RequiredScope = "tenant_user"
                };

                if (saved.IsHidden)
                    availableItems.Add(grpNode);
                else
                    visibleFlatNodes.Add(grpNode);
            }

            // 3) Ağaç oluşturma (max derinlik 1; üst grubu bulunamayan öğe köke düşer)
            var visibleGroupsByKey = visibleFlatNodes
                .Where(n => n.ItemKind == "group")
                .ToDictionary(n => n.Key, StringComparer.OrdinalIgnoreCase);

            var rootNodes = new List<NavigationNodeDto>();
            foreach (var node in visibleFlatNodes.OrderBy(n => n.SortOrder).ThenBy(n => n.Title, StringComparer.OrdinalIgnoreCase))
            {
                if (node.ItemKind != "group" &&
                    !string.IsNullOrWhiteSpace(node.ParentKey) &&
                    visibleGroupsByKey.TryGetValue(node.ParentKey, out var parentGroup))
                {
                    parentGroup.Children.Add(node);
                }
                else
                {
                    node.ParentKey = null;
                    rootNodes.Add(node);
                }
            }

            foreach (var grp in rootNodes.Where(n => n.ItemKind == "group"))
            {
                grp.Children = grp.Children
                    .OrderBy(c => c.SortOrder)
                    .ThenBy(c => c.Title, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            rootNodes = rootNodes
                .OrderBy(n => n.SortOrder)
                .ThenBy(n => n.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var previewMain = FilterTreeForUser(rootNodes, pinnedFooter, isTenantAdmin: true);

            return new LeftMenuEditorDto
            {
                CatalogSource = catalog.CatalogSource,
                LayoutVersion = layoutRow?.Version ?? 0,
                UpdatedUtc = layoutRow?.UpdatedUtc,
                UpdatedByUserName = layoutRow?.UpdatedByUserName,
                AvailableItems = availableItems.OrderBy(x => x.Title, StringComparer.OrdinalIgnoreCase).ToList(),
                MenuItems = rootNodes,
                PinnedFooterItem = pinnedFooter,
                PreviewMainMenu = previewMain
            };
        }

        private static List<NavigationNodeDto> FilterTreeForUser(
            List<NavigationNodeDto> rootNodes,
            NavigationNodeDto pinnedFooter,
            bool isTenantAdmin)
        {
            var filtered = new List<NavigationNodeDto>();

            foreach (var node in rootNodes)
            {
                if (node.ItemKind == "group")
                {
                    var children = node.Children
                        .Where(c => isTenantAdmin || !string.Equals(c.RequiredScope, "tenant_admin", StringComparison.OrdinalIgnoreCase))
                        .Select(CloneLeaf)
                        .ToList();

                    // Altında görünür öğe kalmayan grup otomatik gizlenir.
                    if (children.Count == 0) continue;

                    var grpClone = CloneLeaf(node);
                    grpClone.Children = children;
                    filtered.Add(grpClone);
                }
                else
                {
                    if (!isTenantAdmin && string.Equals(node.RequiredScope, "tenant_admin", StringComparison.OrdinalIgnoreCase))
                        continue;

                    filtered.Add(CloneLeaf(node));
                }
            }

            if (pinnedFooter != null)
                filtered.Add(CloneLeaf(pinnedFooter));

            return filtered;
        }

        private static List<NavigationNodeDto> BuildSettingsAccordion(
            List<CatalogMenuItemSnapshot> allowedItems,
            bool isTenantAdmin)
        {
            var settingsItems = allowedItems
                .Where(i => i.MenuArea == "settings")
                .OrderBy(i => i.SortOrder)
                .ToList();

            var groups = settingsItems
                .Where(i => i.ItemKind == "group")
                .Select(g => new NavigationNodeDto
                {
                    Key = g.Key,
                    Title = g.Title,
                    DefaultTitle = g.Title,
                    RouteKey = null,
                    IconKey = g.IconKey,
                    ItemKind = "group",
                    ParentKey = null,
                    SortOrder = g.SortOrder,
                    IsSystem = g.IsSystem,
                    ModuleCode = g.ModuleCode,
                    RequiredScope = g.RequiredScope
                })
                .ToList();

            var groupsByKey = groups.ToDictionary(g => g.Key, StringComparer.OrdinalIgnoreCase);

            foreach (var leaf in settingsItems.Where(i => i.ItemKind != "group"))
            {
                if (!isTenantAdmin && string.Equals(leaf.RequiredScope, "tenant_admin", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!string.IsNullOrWhiteSpace(leaf.ParentKey) &&
                    groupsByKey.TryGetValue(leaf.ParentKey, out var parent))
                {
                    parent.Children.Add(new NavigationNodeDto
                    {
                        Key = leaf.Key,
                        Title = leaf.Title,
                        DefaultTitle = leaf.Title,
                        RouteKey = leaf.RouteKey,
                        IconKey = leaf.IconKey,
                        ItemKind = "item",
                        ParentKey = leaf.ParentKey,
                        SortOrder = leaf.SortOrder,
                        IsSystem = leaf.IsSystem,
                        ModuleCode = leaf.ModuleCode,
                        RequiredScope = leaf.RequiredScope
                    });
                }
            }

            // Boş kalan accordion başlıklarını gizle.
            return groups
                .Where(g => g.Children.Count > 0)
                .OrderBy(g => g.SortOrder)
                .ToList();
        }

        private static NavigationNodeDto CloneLeaf(NavigationNodeDto src) => new()
        {
            Key = src.Key,
            Title = src.Title,
            DefaultTitle = src.DefaultTitle,
            RouteKey = src.RouteKey,
            IconKey = src.IconKey,
            ItemKind = src.ItemKind,
            ParentKey = src.ParentKey,
            SortOrder = src.SortOrder,
            IsPinned = src.IsPinned,
            IsSystem = src.IsSystem,
            IsCustomGroup = src.IsCustomGroup,
            IsNewFromCatalog = src.IsNewFromCatalog,
            ModuleCode = src.ModuleCode,
            RequiredScope = src.RequiredScope,
            Children = new List<NavigationNodeDto>()
        };
    }
}