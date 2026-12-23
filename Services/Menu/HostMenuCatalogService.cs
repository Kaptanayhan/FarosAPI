// Path: FarosAPI.WebApi/Services/Menu/HostMenuCatalogService.cs
using System;
using System.Collections.Generic;
using System.Linq;
using DevExpress.Data.Filtering;
using DevExpress.Xpo;
using DevExpress.Xpo.DB;
using DevExpress.Xpo.Metadata;
using FarosAPI.WebApi.API.Menu;
using FarosAPI.WebApi.HostAdmin.Host;
using FarosAPI.WebApi.HostAdmin.Shared;
using Microsoft.Extensions.Configuration;

namespace FarosAPI.WebApi.Services.Menu
{
    public sealed class CatalogModuleSnapshot
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public bool IsCore { get; set; }
        public bool IsActive { get; set; }
        public bool IsSubscribed { get; set; }
        public int SortOrder { get; set; }
        public int MenuItemCount { get; set; }
    }

    public sealed class CatalogMenuItemSnapshot
    {
        public string Key { get; set; }
        public string ParentKey { get; set; }
        public string Title { get; set; }
        public string RouteKey { get; set; }
        public string MenuArea { get; set; }
        public string ItemKind { get; set; }
        public string IconKey { get; set; }
        public string RequiredScope { get; set; }
        public bool IsPinned { get; set; }
        public bool IsSystem { get; set; }
        public bool IsVisible { get; set; }
        public int SortOrder { get; set; }
        public string ModuleCode { get; set; }
    }

    public sealed class TenantCatalogSnapshot
    {
        public string CatalogSource { get; set; } = "database";
        public string TenantName { get; set; }
        public List<CatalogModuleSnapshot> Modules { get; set; } = new();
        public List<CatalogMenuItemSnapshot> AllowedMenuItems { get; set; } = new();
    }

    public static class HostMenuCatalogService
    {
        private sealed record SeedModuleSpec(
            string Code,
            string Name,
            bool IsCore,
            int SortOrder,
            SeedMenuItemSpec[] Items);

        private sealed record SeedMenuItemSpec(
            string Key,
            string ParentKey,
            string Title,
            string RouteKey,
            string MenuArea,
            string ItemKind,
            string IconKey,
            string RequiredScope,
            bool IsPinned,
            bool IsSystem,
            int SortOrder);

        // Başlangıç kataloğu: yalnızca canlıda karşılığı olan ekranları içerir (ölü link yok).
        // CompanyContact artık ayrı menü maddesi değil, Firmalar (clients) kartının sekmesi olacak.
        private static readonly SeedModuleSpec[] DefaultSeed =
        {
            new(
                Code: "CORE",
                Name: "Faros Çekirdek & Ayarlar",
                IsCore: true,
                SortOrder: 10,
                Items: new[]
                {
                    // --- ANA SOL MENÜ (main) ---
                    new SeedMenuItemSpec("dashboard", null, "Genel Bakış", "dashboard", "main", "item", "layout-dashboard", "tenant_user", false, false, 10),
                    new SeedMenuItemSpec("clients", null, "Firmalar", "companies", "main", "item", "building-2", "tenant_user", false, false, 20),
                    new SeedMenuItemSpec("ships", null, "Gemiler", "ships", "main", "item", "ship", "tenant_user", false, false, 30),
                    new SeedMenuItemSpec("settings", null, "Ayarlar", "settings", "main", "item", "settings", "tenant_user", true, true, 9999),

                    // --- SETTINGS İKİNCİL ACCORDION PANELİ (settings) ---
                    new SeedMenuItemSpec("settings.grp.general", null, "Genel & Marka", null, "settings", "group", "sliders-horizontal", "tenant_admin", false, true, 10),
                    new SeedMenuItemSpec("settings.general.company", "settings.grp.general", "Genel Ayarlar", "settings-general", "settings", "item", "settings-2", "tenant_admin", false, false, 10),
                    new SeedMenuItemSpec("settings.general.localization", "settings.grp.general", "Dil & Saat Dilimi", "settings-localization", "settings", "item", "globe", "tenant_admin", false, false, 20),

                    new SeedMenuItemSpec("settings.grp.access", null, "Erişim & Kullanıcılar", null, "settings", "group", "shield-check", "tenant_user", false, true, 20),
                    new SeedMenuItemSpec("settings.access.profile", "settings.grp.access", "Profilim", "settings-profile", "settings", "item", "user-circle", "tenant_user", false, true, 10),
                    new SeedMenuItemSpec("settings.access.users", "settings.grp.access", "Kullanıcılar", "users", "settings", "item", "users", "tenant_admin", false, true, 20),

                    new SeedMenuItemSpec("settings.grp.drive", null, "Drive & Entegrasyonlar", null, "settings", "group", "hard-drive", "tenant_admin", false, true, 30),
                    new SeedMenuItemSpec("settings.drive.permissions", "settings.grp.drive", "Google Drive Yetkileri", "drive-permissions", "settings", "item", "folder-lock", "tenant_admin", false, true, 10),

                    new SeedMenuItemSpec("settings.grp.system", null, "Arayüz & Sistem", null, "settings", "group", "layout-template", "tenant_admin", false, true, 40),
                    new SeedMenuItemSpec("settings.system.left-menu", "settings.grp.system", "Sol Menü Düzenleyici", "settings-left-menu", "settings", "item", "panel-left", "tenant_admin", false, true, 10),
                    new SeedMenuItemSpec("settings.system.sequences", "settings.grp.system", "Numaralandırma", "document-sequences", "settings", "item", "hash", "tenant_admin", false, false, 20),
                    new SeedMenuItemSpec("settings.system.modules", "settings.grp.system", "Abone Olunan Modüller", "settings-modules", "settings", "item", "blocks", "tenant_admin", false, false, 30)
                })
        };

        private static string GetHostConnectionString(IConfiguration configuration)
        {
            var conn = configuration.GetConnectionString("ConnectionString");
            if (string.IsNullOrWhiteSpace(conn))
                throw new InvalidOperationException("Host veritabanı bağlantı dizesi ('ConnectionString') bulunamadı.");

            conn = conn.Trim();
            if (!conn.Contains("XpoProvider=", StringComparison.OrdinalIgnoreCase))
                conn = $"XpoProvider=MSSqlServer;{conn}";

            return conn;
        }

        private static T WithHostUnitOfWork<T>(IConfiguration configuration, Func<UnitOfWork, T> action)
        {
            var conn = GetHostConnectionString(configuration);
            var dict = new ReflectionDictionary();
            dict.GetDataStoreSchema(
                typeof(ModuleDefinition),
                typeof(MenuItemDefinition),
                typeof(CustomTenant),
                typeof(TenantModuleSubscription));

            IDataLayer dataLayer = null;
            IDisposable[] objectsToDispose = null;

            try
            {
                dataLayer = XpoDefault.GetDataLayer(
                    conn,
                    dict,
                    AutoCreateOption.SchemaAlreadyExists,
                    out objectsToDispose);

                using var uow = new UnitOfWork(dataLayer);
                return action(uow);
            }
            finally
            {
                (dataLayer as IDisposable)?.Dispose();
                if (objectsToDispose != null)
                {
                    foreach (var item in objectsToDispose)
                        item?.Dispose();
                }
            }
        }

        public static TenantCatalogSnapshot LoadTenantCatalog(IConfiguration configuration, Guid tenantId)
        {
            return WithHostUnitOfWork(configuration, uow =>
            {
                var tenant = uow.FindObject<CustomTenant>(CriteriaOperator.Parse("Oid = ?", tenantId));
                var tenantName = tenant?.Name;

                var dbModules = new XPCollection<ModuleDefinition>(uow).ToList();
                var dbItems = new XPCollection<MenuItemDefinition>(uow).ToList();

                // Host DB henüz seed edilmediyse boş ekran oluşmasın diye güvenli başlangıç kataloğunu döndür.
                if (dbItems.Count == 0)
                    return BuildFallbackSnapshot(tenantName);

                var subscribedModuleIds = new XPCollection<TenantModuleSubscription>(
                        uow,
                        CriteriaOperator.Parse("IsActive = true And Tenant.Oid = ?", tenantId))
                    .Where(s => s.Module != null)
                    .Select(s => s.Module.Oid)
                    .ToHashSet();

                var activeAllowedModuleIds = new HashSet<Guid>();
                var moduleSnapshots = new List<CatalogModuleSnapshot>();

                foreach (var mod in dbModules.OrderBy(m => m.SortOrder).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase))
                {
                    bool isSubscribed = mod.IsActive && (mod.IsCore || subscribedModuleIds.Contains(mod.Oid));
                    if (isSubscribed)
                        activeAllowedModuleIds.Add(mod.Oid);

                    var itemCount = dbItems.Count(i =>
                        i.Module != null && i.Module.Oid == mod.Oid &&
                        i.IsVisible &&
                        !string.Equals(NormalizeItemKind(i.ItemKind), "group", StringComparison.OrdinalIgnoreCase));

                    moduleSnapshots.Add(new CatalogModuleSnapshot
                    {
                        Code = mod.Code,
                        Name = mod.Name,
                        IsCore = mod.IsCore,
                        IsActive = mod.IsActive,
                        IsSubscribed = isSubscribed,
                        SortOrder = mod.SortOrder,
                        MenuItemCount = itemCount
                    });
                }

                var allowedItems = dbItems
                    .Where(i =>
                        i.Module != null &&
                        activeAllowedModuleIds.Contains(i.Module.Oid) &&
                        i.IsVisible &&
                        !string.IsNullOrWhiteSpace(i.Key))
                    .Select(i => new CatalogMenuItemSnapshot
                    {
                        Key = i.Key.Trim(),
                        ParentKey = string.IsNullOrWhiteSpace(i.ParentKey) ? null : i.ParentKey.Trim(),
                        Title = string.IsNullOrWhiteSpace(i.Title) ? i.Key.Trim() : i.Title.Trim(),
                        RouteKey = string.IsNullOrWhiteSpace(i.RouteKey) ? null : i.RouteKey.Trim(),
                        MenuArea = NormalizeArea(i.MenuArea),
                        ItemKind = NormalizeItemKind(i.ItemKind),
                        IconKey = string.IsNullOrWhiteSpace(i.IconKey) ? null : i.IconKey.Trim(),
                        RequiredScope = NormalizeScope(i.RequiredScope),
                        IsPinned = i.IsPinned || string.Equals(i.Key.Trim(), "settings", StringComparison.OrdinalIgnoreCase),
                        IsSystem = i.IsSystem || string.Equals(i.Key.Trim(), "settings", StringComparison.OrdinalIgnoreCase),
                        IsVisible = i.IsVisible,
                        SortOrder = i.SortOrder,
                        ModuleCode = i.Module.Code
                    })
                    .OrderBy(i => i.SortOrder)
                    .ThenBy(i => i.Title, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return new TenantCatalogSnapshot
                {
                    CatalogSource = "database",
                    TenantName = tenantName,
                    Modules = moduleSnapshots,
                    AllowedMenuItems = allowedItems
                };
            });
        }

        public static List<CatalogModuleDto> GetAllCatalogModules(IConfiguration configuration)
        {
            return WithHostUnitOfWork(configuration, uow =>
            {
                var dbModules = new XPCollection<ModuleDefinition>(uow).ToList();
                var dbItems = new XPCollection<MenuItemDefinition>(uow).ToList();

                return dbModules
                    .OrderBy(m => m.SortOrder)
                    .ThenBy(m => m.Code, StringComparer.OrdinalIgnoreCase)
                    .Select(m => new CatalogModuleDto
                    {
                        Code = m.Code,
                        Name = m.Name,
                        IsCore = m.IsCore,
                        IsActive = m.IsActive,
                        SortOrder = m.SortOrder,
                        MenuItems = dbItems
                            .Where(i => i.Module != null && i.Module.Oid == m.Oid)
                            .OrderBy(i => i.MenuArea)
                            .ThenBy(i => i.SortOrder)
                            .Select(i => new CatalogMenuItemDto
                            {
                                Key = i.Key,
                                ParentKey = i.ParentKey,
                                Title = i.Title,
                                RouteKey = i.RouteKey,
                                MenuArea = NormalizeArea(i.MenuArea),
                                ItemKind = NormalizeItemKind(i.ItemKind),
                                IconKey = i.IconKey,
                                RequiredScope = NormalizeScope(i.RequiredScope),
                                IsPinned = i.IsPinned,
                                IsSystem = i.IsSystem,
                                IsVisible = i.IsVisible,
                                SortOrder = i.SortOrder
                            })
                            .ToList()
                    })
                    .ToList();
            });
        }

        // Idempotent başlangıç kataloğu seed'i: mevcut kayıtları ezmez, yalnızca eksikleri ekler.
        public static CatalogSeedResultDto SeedDefaults(IConfiguration configuration)
        {
            return WithHostUnitOfWork(configuration, uow =>
            {
                var result = new CatalogSeedResultDto { Success = true };

                foreach (var modSpec in DefaultSeed)
                {
                    var module = uow.FindObject<ModuleDefinition>(CriteriaOperator.Parse("Code = ?", modSpec.Code));
                    if (module == null)
                    {
                        module = new ModuleDefinition(uow)
                        {
                            Code = modSpec.Code,
                            Name = modSpec.Name,
                            IsCore = modSpec.IsCore,
                            IsActive = true,
                            SortOrder = modSpec.SortOrder
                        };
                        result.CreatedModules++;
                    }
                    else
                    {
                        result.ExistingModules++;
                    }

                    foreach (var itemSpec in modSpec.Items)
                    {
                        var existingItem = uow.FindObject<MenuItemDefinition>(CriteriaOperator.Parse("Key = ?", itemSpec.Key));
                        if (existingItem != null)
                        {
                            result.ExistingMenuItems++;
                            continue;
                        }

                        _ = new MenuItemDefinition(uow)
                        {
                            Module = module,
                            Key = itemSpec.Key,
                            ParentKey = itemSpec.ParentKey,
                            Title = itemSpec.Title,
                            RouteKey = itemSpec.RouteKey,
                            MenuArea = itemSpec.MenuArea,
                            ItemKind = itemSpec.ItemKind,
                            IconKey = itemSpec.IconKey,
                            RequiredScope = itemSpec.RequiredScope,
                            IsPinned = itemSpec.IsPinned,
                            IsSystem = itemSpec.IsSystem,
                            IsVisible = true,
                            SortOrder = itemSpec.SortOrder
                        };
                        result.CreatedMenuItems++;
                    }
                }

                uow.CommitChanges();

                result.TotalModules = new XPCollection<ModuleDefinition>(uow).Count;
                result.TotalMenuItems = new XPCollection<MenuItemDefinition>(uow).Count;
                return result;
            });
        }

        private static TenantCatalogSnapshot BuildFallbackSnapshot(string tenantName)
        {
            var modules = DefaultSeed.Select(m => new CatalogModuleSnapshot
            {
                Code = m.Code,
                Name = m.Name,
                IsCore = m.IsCore,
                IsActive = true,
                IsSubscribed = true,
                SortOrder = m.SortOrder,
                MenuItemCount = m.Items.Count(i => i.ItemKind != "group")
            }).ToList();

            var items = DefaultSeed
                .SelectMany(m => m.Items.Select(i => new CatalogMenuItemSnapshot
                {
                    Key = i.Key,
                    ParentKey = i.ParentKey,
                    Title = i.Title,
                    RouteKey = i.RouteKey,
                    MenuArea = i.MenuArea,
                    ItemKind = i.ItemKind,
                    IconKey = i.IconKey,
                    RequiredScope = i.RequiredScope,
                    IsPinned = i.IsPinned,
                    IsSystem = i.IsSystem,
                    IsVisible = true,
                    SortOrder = i.SortOrder,
                    ModuleCode = m.Code
                }))
                .ToList();

            return new TenantCatalogSnapshot
            {
                CatalogSource = "fallback",
                TenantName = tenantName,
                Modules = modules,
                AllowedMenuItems = items
            };
        }

        private static string NormalizeArea(string value)
            => string.Equals(value?.Trim(), "settings", StringComparison.OrdinalIgnoreCase) ? "settings" : "main";

        private static string NormalizeItemKind(string value)
            => string.Equals(value?.Trim(), "group", StringComparison.OrdinalIgnoreCase) ? "group" : "item";

        private static string NormalizeScope(string value)
            => string.Equals(value?.Trim(), "tenant_admin", StringComparison.OrdinalIgnoreCase) ? "tenant_admin" : "tenant_user";
    }
}