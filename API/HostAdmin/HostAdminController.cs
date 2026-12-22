// Path: FarosAPI.WebApi/API/HostAdmin/HostAdminController.cs
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.MultiTenancy;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using FarosAPI.WebApi.HostAdmin.Host;
using FarosAPI.WebApi.HostAdmin.Shared;
using FarosAPI.WebApi.Services.Google;
using Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using System.Data.Common;
using System.IO;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace FarosAPI.WebApi.API.HostAdmin
{
    [ApiController]
    [Authorize]
    [Route("api/admin")]
    public class HostAdminController : ControllerBase
    {
        private static readonly Regex ValidDatabaseNameRegex =
            new(@"^[a-zA-Z0-9_]{1,128}$", RegexOptions.Compiled);

        private readonly INonSecuredObjectSpaceFactory _objectSpaceFactory;
        private readonly ITenantProvider _tenantProvider;
        private readonly IConfiguration _configuration;
        private readonly GoogleDriveService _driveService;
        private readonly IWebHostEnvironment _env;

        public HostAdminController(
            INonSecuredObjectSpaceFactory objectSpaceFactory,
            ITenantProvider tenantProvider,
            IConfiguration configuration,
            GoogleDriveService driveService,
            IWebHostEnvironment env)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _tenantProvider = tenantProvider;
            _configuration = configuration;
            _driveService = driveService;
            _env = env;
        }

        private bool IsHostAdmin()
        {
            var tenantClaim = User.FindFirst("TenantId")?.Value;
            bool hasTenant = _tenantProvider?.TenantId.HasValue == true || Guid.TryParse(tenantClaim, out _);
            if (hasTenant) return false;

            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdClaim, out var userId)) return false;

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<PermissionPolicyUser>();
            var user = os.GetObjectByKey<PermissionPolicyUser>(userId);
            return user != null && user.IsActive && user.Roles.Any(r =>
                r.IsAdministrative ||
                string.Equals(r.Name, "Administrators", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r.Name, "Admin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r.Name, "HostAdmin", StringComparison.OrdinalIgnoreCase));
        }

        private ActionResult ForbiddenHostOnly() =>
            StatusCode(StatusCodes.Status403Forbidden, new
            {
                Code = "HOST_ADMIN_CONTEXT",
                Message = "Bu işlem yalnızca Host Admin hesabı ile yapılabilir."
            });

        private IObjectSpace CreateHostObjectSpace<T>() =>
            _objectSpaceFactory.CreateNonSecuredObjectSpace<T>();

        private string GetDrivePresetsFilePath() =>
            Path.Combine(_env.ContentRootPath, "Config", "drive-root-presets.json");

        private DriveRootPresetsCatalog TryLoadPresetsSafe()
        {
            try
            {
                return GoogleDriveService.LoadRootPresets(GetDrivePresetsFilePath());
            }
            catch
            {
                return null;
            }
        }

        private bool TryNormalizeBusinessTypeTag(
                    string rawValue,
                    string currentValue,
                    bool isCreate,
                    DriveRootPresetsCatalog presets,
                    out string normalized,
                    out string error)
        {
            error = null;
            var candidate = string.IsNullOrWhiteSpace(rawValue) ? null : rawValue.Trim();
            normalized = candidate;
            if (candidate == null) return true;

            if (presets == null)
            {
                if (!isCreate && string.Equals(candidate, currentValue, StringComparison.OrdinalIgnoreCase))
                {
                    normalized = currentValue;
                    return true;
                }

                error = "drive-root-presets.json okunamadığı için BusinessTypeTag doğrulanamadı.";
                return false;
            }

            var match = presets.BusinessTypes.FirstOrDefault(
                b => string.Equals(b.Code, candidate, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                normalized = match.Code;
                return true;
            }

            if (!isCreate && string.Equals(candidate, currentValue, StringComparison.OrdinalIgnoreCase))
            {
                normalized = currentValue;
                return true;
            }

            var validCodes = string.Join(", ", presets.BusinessTypes.Select(b => b.Code));
            error = $"Geçersiz BusinessTypeTag değeri: '{candidate}'. Geçerli değerler: {validCodes}";
            return false;
        }

        private static DateTime? NormalizeUtc(DateTime? value)
        {
            if (!value.HasValue) return null;
            return value.Value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                : value.Value.ToUniversalTime();
        }

        // ---------------- DRIVE PRESET CATALOG ----------------

        [HttpGet("drive/business-types")]
        public ActionResult<DriveRootPresetsCatalog> GetDriveBusinessTypes()
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            try
            {
                var catalog = GoogleDriveService.LoadRootPresets(GetDrivePresetsFilePath());
                return Ok(catalog);
            }
            catch (FileNotFoundException ex)
            {
                return NotFound(new { Code = "DRIVE_PRESETS_MISSING", Message = ex.Message });
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is JsonException)
            {
                return BadRequest(new { Code = "DRIVE_PRESETS_INVALID", Message = ex.Message });
            }
        }

        // ---------------- TENANTS ----------------

        [HttpGet("tenants")]
        public ActionResult<List<CustomTenantDto>> GetTenants()
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            var presets = TryLoadPresetsSafe();
            using var os = CreateHostObjectSpace<CustomTenant>();
            var list = os.GetObjectsQuery<CustomTenant>()
                .OrderBy(t => t.Name)
                .ToList()
                .Select(t => MapTenant(t, presets))
                .ToList();

            return Ok(list);
        }

        [HttpGet("tenants/{id:guid}")]
        public ActionResult<CustomTenantDto> GetTenant(Guid id)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            var presets = TryLoadPresetsSafe();
            using var os = CreateHostObjectSpace<CustomTenant>();
            var tenant = os.GetObjectByKey<CustomTenant>(id);
            if (tenant == null) return NotFound();

            return Ok(MapTenant(tenant, presets));
        }

        [HttpPost("tenants")]
        public ActionResult<CustomTenantDto> CreateTenant([FromBody] CustomTenantUpsertRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (string.IsNullOrWhiteSpace(req?.Name))
                return BadRequest(new { Message = "Tenant adı zorunludur." });

            var presets = TryLoadPresetsSafe();
            if (!TryNormalizeBusinessTypeTag(req.BusinessTypeTag, currentValue: null, isCreate: true, presets, out var normalizedBusinessType, out var btError))
                return BadRequest(new { Code = "INVALID_BUSINESS_TYPE", Message = btError });

            using var os = CreateHostObjectSpace<CustomTenant>();
            var name = req.Name.Trim();
            if (os.FirstOrDefault<CustomTenant>(t => t.Name == name) != null)
                return Conflict(new { Message = "Bu isimde bir tenant zaten mevcut." });

            if (!TryResolveConnectionStringForCreate(name, req, out var connectionString, out var connError, out var isServerConfigError))
            {
                return isServerConfigError
                    ? StatusCode(StatusCodes.Status500InternalServerError, new { Code = "HOST_CONNSTR_MISSING", Message = connError })
                    : BadRequest(new { Message = connError });
            }

            var tenant = os.CreateObject<CustomTenant>();
            ApplyTenantFields(tenant, req, normalizedBusinessType);
            tenant.ConnectionString = connectionString;
            os.CommitChanges();

            return CreatedAtAction(nameof(GetTenant), new { id = tenant.Oid }, MapTenant(tenant, presets));
        }

        [HttpPut("tenants/{id:guid}")]
        public ActionResult<CustomTenantDto> UpdateTenant(Guid id, [FromBody] CustomTenantUpsertRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (req == null)
                return BadRequest(new { Message = "Geçersiz istek gövdesi." });

            var presets = TryLoadPresetsSafe();
            using var os = CreateHostObjectSpace<CustomTenant>();
            var tenant = os.GetObjectByKey<CustomTenant>(id);
            if (tenant == null) return NotFound();

            if (!TryNormalizeBusinessTypeTag(req.BusinessTypeTag, tenant.BusinessTypeTag, isCreate: false, presets, out var normalizedBusinessType, out var btError))
                return BadRequest(new { Code = "INVALID_BUSINESS_TYPE", Message = btError });

            var effectiveName = tenant.Name;
            if (!string.IsNullOrWhiteSpace(req.Name))
            {
                var name = req.Name.Trim();
                var exists = os.FirstOrDefault<CustomTenant>(t => t.Name == name && t.Oid != id);
                if (exists != null)
                    return Conflict(new { Message = "Bu isimde başka bir tenant zaten mevcut." });
                effectiveName = name;
            }

            if (!TryResolveConnectionStringForUpdate(effectiveName, tenant.ConnectionString, req, out var connectionString, out var connError, out var isServerConfigError))
            {
                return isServerConfigError
                    ? StatusCode(StatusCodes.Status500InternalServerError, new { Code = "HOST_CONNSTR_MISSING", Message = connError })
                    : BadRequest(new { Message = connError });
            }

            ApplyTenantFields(tenant, req, normalizedBusinessType);
            tenant.ConnectionString = connectionString;
            os.CommitChanges();

            return Ok(MapTenant(tenant, presets));
        }

        [HttpDelete("tenants/{id:guid}")]
        public IActionResult DeleteTenant(Guid id)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<CustomTenant>();
            var tenant = os.GetObjectByKey<CustomTenant>(id);
            if (tenant == null) return NotFound();

            os.Delete(tenant);
            os.CommitChanges();
            return NoContent();
        }

        // ---------------- TENANT DRIVE ----------------

        [HttpPost("tenants/{id:guid}/drive/test")]
        public async Task<IActionResult> TestTenantDrive(Guid id, CancellationToken ct)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            return await RunTenantDriveActionAsync(id, async _ =>
                Ok(await _driveService.TestConnectionAsync(ct)));
        }

        [HttpPost("tenants/{id:guid}/drive/test-write")]
        public async Task<IActionResult> TestTenantDriveWrite(
            Guid id,
            [FromQuery] bool keepArtifacts = false,
            CancellationToken ct = default)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            return await RunTenantDriveActionAsync(id, async ctx =>
                Ok(await _driveService.RunWriteDeleteTestAsync(ctx.TenantName, keepArtifacts, ct)));
        }

        [HttpDelete("tenants/{id:guid}/drive/test-artifacts")]
        public async Task<IActionResult> CleanupTenantDriveTestArtifacts(
            Guid id,
            [FromQuery] string folderId = null,
            CancellationToken ct = default)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            return await RunTenantDriveActionAsync(id, async _ =>
                Ok(await _driveService.CleanupTestArtifactsAsync(folderId, ct)));
        }

        [HttpPost("tenants/{id:guid}/drive/sync-presets")]
        public async Task<IActionResult> SyncTenantDrivePresets(Guid id, CancellationToken ct)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            return await RunTenantDriveActionAsync(id, async ctx =>
                Ok(await _driveService.SyncRootPresetsAsync(
                    GetDrivePresetsFilePath(),
                    ctx.BusinessTypeTag,
                    ct)));
        }

        private async Task<IActionResult> RunTenantDriveActionAsync(
            Guid tenantId,
            Func<TenantDriveContext, Task<IActionResult>> action)
        {
            try
            {
                TenantDriveContext ctx;
                using (var os = CreateHostObjectSpace<CustomTenant>())
                {
                    var tenant = os.GetObjectByKey<CustomTenant>(tenantId);
                    if (tenant == null)
                        return NotFound(new { Code = "TENANT_NOT_FOUND", Message = "Tenant bulunamadı." });

                    if (string.IsNullOrWhiteSpace(tenant.DriveRootFolderId))
                        return BadRequest(new { Code = "DRIVE_ROOT_MISSING", Message = "Bu tenant için DriveRootFolderId tanımlı değil." });

                    ctx = new TenantDriveContext(tenant.Name, tenant.BusinessTypeTag);
                    _driveService.Initialize(tenant);
                }

                return await action(ctx);
            }
            catch (GoogleApiException ex)
            {
                return StatusCode((int)ex.HttpStatusCode, new
                {
                    Code = "DRIVE_API_ERROR",
                    StatusCode = (int)ex.HttpStatusCode,
                    Message = ex.Error?.Message ?? ex.Message
                });
            }
            catch (Exception ex) when (
                ex is InvalidOperationException ||
                ex is UserFriendlyException ||
                ex is FileNotFoundException ||
                ex is ArgumentException ||
                ex is JsonException)
            {
                return BadRequest(new { Code = "DRIVE_CONFIG_ERROR", Message = ex.Message });
            }
        }

        private sealed record TenantDriveContext(string TenantName, string BusinessTypeTag);

        // ---------------- TENANT MODULE SUBSCRIPTIONS ----------------

        [HttpGet("tenants/{tenantId:guid}/modules")]
        public ActionResult<List<TenantModuleSubscriptionDto>> GetTenantModules(Guid tenantId)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<CustomTenant>();
            var tenant = os.GetObjectByKey<CustomTenant>(tenantId);
            if (tenant == null) return NotFound();

            return Ok(tenant.ModuleSubscriptions.Select(MapSubscription).ToList());
        }

        [HttpPost("tenants/{tenantId:guid}/modules")]
        public ActionResult<TenantModuleSubscriptionDto> AddTenantModule(
            Guid tenantId,
            [FromBody] TenantModuleSubscriptionRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (req == null)
                return BadRequest(new { Message = "Geçersiz istek gövdesi." });

            using var os = CreateHostObjectSpace<CustomTenant>();
            var tenant = os.GetObjectByKey<CustomTenant>(tenantId);
            if (tenant == null) return NotFound(new { Message = "Tenant bulunamadı." });

            var module = os.GetObjectByKey<ModuleDefinition>(req.ModuleId);
            if (module == null) return NotFound(new { Message = "Modül bulunamadı." });

            var duplicate = tenant.ModuleSubscriptions.FirstOrDefault(s => s.Module != null && s.Module.Oid == module.Oid);
            if (duplicate != null)
                return Conflict(new { Message = "Bu modül zaten tenant'a tanımlı." });

            var sub = os.CreateObject<TenantModuleSubscription>();
            sub.Tenant = tenant;
            sub.Module = module;
            sub.IsActive = req.IsActive;
            os.CommitChanges();

            return Ok(MapSubscription(sub));
        }

        [HttpPut("tenants/{tenantId:guid}/modules/{subscriptionId:guid}")]
        public ActionResult<TenantModuleSubscriptionDto> UpdateTenantModule(
            Guid tenantId,
            Guid subscriptionId,
            [FromBody] TenantModuleSubscriptionRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (req == null)
                return BadRequest(new { Message = "Geçersiz istek gövdesi." });

            using var os = CreateHostObjectSpace<TenantModuleSubscription>();
            var sub = os.GetObjectByKey<TenantModuleSubscription>(subscriptionId);
            if (sub == null || sub.Tenant == null || sub.Tenant.Oid != tenantId) return NotFound();

            if (req.ModuleId != Guid.Empty && (sub.Module == null || sub.Module.Oid != req.ModuleId))
            {
                var module = os.GetObjectByKey<ModuleDefinition>(req.ModuleId);
                if (module == null) return NotFound(new { Message = "Modül bulunamadı." });
                sub.Module = module;
            }

            sub.IsActive = req.IsActive;
            os.CommitChanges();

            return Ok(MapSubscription(sub));
        }

        [HttpDelete("tenants/{tenantId:guid}/modules/{subscriptionId:guid}")]
        public IActionResult DeleteTenantModule(Guid tenantId, Guid subscriptionId)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<TenantModuleSubscription>();
            var sub = os.GetObjectByKey<TenantModuleSubscription>(subscriptionId);
            if (sub == null || sub.Tenant == null || sub.Tenant.Oid != tenantId) return NotFound();

            os.Delete(sub);
            os.CommitChanges();
            return NoContent();
        }

        // ---------------- MODULES ----------------

        [HttpGet("modules")]
        public ActionResult<List<ModuleDefinitionDto>> GetModules()
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<ModuleDefinition>();
            var list = os.GetObjectsQuery<ModuleDefinition>()
                .OrderBy(m => m.SortOrder)
                .ThenBy(m => m.Name)
                .ToList()
                .Select(MapModule)
                .ToList();

            return Ok(list);
        }

        [HttpGet("modules/{id:guid}")]
        public ActionResult<ModuleDefinitionDto> GetModule(Guid id)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<ModuleDefinition>();
            var module = os.GetObjectByKey<ModuleDefinition>(id);
            if (module == null) return NotFound();

            return Ok(MapModule(module));
        }

        [HttpPost("modules")]
        public ActionResult<ModuleDefinitionDto> CreateModule([FromBody] ModuleDefinitionUpsertRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (string.IsNullOrWhiteSpace(req?.Code) || string.IsNullOrWhiteSpace(req?.Name))
                return BadRequest(new { Message = "Code ve Name alanları zorunludur." });

            using var os = CreateHostObjectSpace<ModuleDefinition>();
            var code = req.Code.Trim().ToUpperInvariant();
            if (os.FirstOrDefault<ModuleDefinition>(m => m.Code == code) != null)
                return Conflict(new { Message = "Bu modül kodu zaten kayıtlı." });

            var module = os.CreateObject<ModuleDefinition>();
            module.Code = code;
            module.Name = req.Name.Trim();
            module.IsActive = req.IsActive;
            module.SortOrder = req.SortOrder;
            os.CommitChanges();

            return CreatedAtAction(nameof(GetModule), new { id = module.Oid }, MapModule(module));
        }

        [HttpPut("modules/{id:guid}")]
        public ActionResult<ModuleDefinitionDto> UpdateModule(Guid id, [FromBody] ModuleDefinitionUpsertRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (req == null)
                return BadRequest(new { Message = "Geçersiz istek gövdesi." });

            using var os = CreateHostObjectSpace<ModuleDefinition>();
            var module = os.GetObjectByKey<ModuleDefinition>(id);
            if (module == null) return NotFound();

            if (!string.IsNullOrWhiteSpace(req.Code))
            {
                var code = req.Code.Trim().ToUpperInvariant();
                if (os.FirstOrDefault<ModuleDefinition>(m => m.Code == code && m.Oid != id) != null)
                    return Conflict(new { Message = "Bu modül kodu başka bir modülde kullanılıyor." });
                module.Code = code;
            }

            if (!string.IsNullOrWhiteSpace(req.Name))
                module.Name = req.Name.Trim();

            module.IsActive = req.IsActive;
            module.SortOrder = req.SortOrder;
            os.CommitChanges();

            return Ok(MapModule(module));
        }

        [HttpDelete("modules/{id:guid}")]
        public IActionResult DeleteModule(Guid id)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<ModuleDefinition>();
            var module = os.GetObjectByKey<ModuleDefinition>(id);
            if (module == null) return NotFound();

            os.Delete(module);
            os.CommitChanges();
            return NoContent();
        }

        // ---------------- MENU ITEMS ----------------

        [HttpGet("menu-items")]
        public ActionResult<List<MenuItemDefinitionDto>> GetMenuItems([FromQuery] Guid? moduleId)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<MenuItemDefinition>();
            var query = os.GetObjectsQuery<MenuItemDefinition>();
            if (moduleId.HasValue)
                query = query.Where(x => x.Module != null && x.Module.Oid == moduleId.Value);

            var list = query
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Title)
                .ToList()
                .Select(MapMenuItem)
                .ToList();

            return Ok(list);
        }

        [HttpGet("menu-items/{id:guid}")]
        public ActionResult<MenuItemDefinitionDto> GetMenuItem(Guid id)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<MenuItemDefinition>();
            var item = os.GetObjectByKey<MenuItemDefinition>(id);
            if (item == null) return NotFound();

            return Ok(MapMenuItem(item));
        }

        [HttpPost("menu-items")]
        public ActionResult<MenuItemDefinitionDto> CreateMenuItem([FromBody] MenuItemDefinitionUpsertRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (req == null || string.IsNullOrWhiteSpace(req.Key) || string.IsNullOrWhiteSpace(req.Title))
                return BadRequest(new { Message = "Key, Title ve ModuleId zorunludur." });

            using var os = CreateHostObjectSpace<MenuItemDefinition>();
            var module = os.GetObjectByKey<ModuleDefinition>(req.ModuleId);
            if (module == null) return NotFound(new { Message = "Bağlı modül bulunamadı." });

            var key = req.Key.Trim();
            if (os.FirstOrDefault<MenuItemDefinition>(m => m.Key == key) != null)
                return Conflict(new { Message = "Bu menü Key değeri zaten mevcut." });

            var item = os.CreateObject<MenuItemDefinition>();
            item.Module = module;
            item.Key = key;
            item.ParentKey = req.ParentKey?.Trim();
            item.Title = req.Title.Trim();
            item.RouteKey = req.RouteKey?.Trim();
            item.IsVisible = req.IsVisible;
            item.SortOrder = req.SortOrder;
            os.CommitChanges();

            return CreatedAtAction(nameof(GetMenuItem), new { id = item.Oid }, MapMenuItem(item));
        }

        [HttpPut("menu-items/{id:guid}")]
        public ActionResult<MenuItemDefinitionDto> UpdateMenuItem(Guid id, [FromBody] MenuItemDefinitionUpsertRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (req == null)
                return BadRequest(new { Message = "Geçersiz istek gövdesi." });

            using var os = CreateHostObjectSpace<MenuItemDefinition>();
            var item = os.GetObjectByKey<MenuItemDefinition>(id);
            if (item == null) return NotFound();

            if (req.ModuleId != Guid.Empty && (item.Module == null || item.Module.Oid != req.ModuleId))
            {
                var module = os.GetObjectByKey<ModuleDefinition>(req.ModuleId);
                if (module == null) return NotFound(new { Message = "Bağlı modül bulunamadı." });
                item.Module = module;
            }

            if (!string.IsNullOrWhiteSpace(req.Key))
            {
                var key = req.Key.Trim();
                if (os.FirstOrDefault<MenuItemDefinition>(m => m.Key == key && m.Oid != id) != null)
                    return Conflict(new { Message = "Bu menü Key değeri başka bir öğede kullanılıyor." });
                item.Key = key;
            }

            item.ParentKey = req.ParentKey?.Trim();
            if (!string.IsNullOrWhiteSpace(req.Title))
                item.Title = req.Title.Trim();
            item.RouteKey = req.RouteKey?.Trim();
            item.IsVisible = req.IsVisible;
            item.SortOrder = req.SortOrder;
            os.CommitChanges();

            return Ok(MapMenuItem(item));
        }

        [HttpDelete("menu-items/{id:guid}")]
        public IActionResult DeleteMenuItem(Guid id)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<MenuItemDefinition>();
            var item = os.GetObjectByKey<MenuItemDefinition>(id);
            if (item == null) return NotFound();

            os.Delete(item);
            os.CommitChanges();
            return NoContent();
        }

        // ---------------- GOOGLE CREDENTIALS ----------------

        [HttpGet("google-credentials")]
        public ActionResult<List<HostGoogleCredentialDto>> GetGoogleCredentials()
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<HostGoogleCredential>();
            var list = os.GetObjectsQuery<HostGoogleCredential>()
                .OrderByDescending(c => c.IsDefault)
                .ThenBy(c => c.CredentialName)
                .ToList()
                .Select(MapCredential)
                .ToList();

            return Ok(list);
        }

        [HttpGet("google-credentials/{id:guid}")]
        public ActionResult<HostGoogleCredentialDto> GetGoogleCredential(Guid id)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<HostGoogleCredential>();
            var cred = os.GetObjectByKey<HostGoogleCredential>(id);
            if (cred == null) return NotFound();

            return Ok(MapCredential(cred));
        }

        [HttpPost("google-credentials")]
        public ActionResult<HostGoogleCredentialDto> CreateGoogleCredential([FromBody] HostGoogleCredentialUpsertRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (string.IsNullOrWhiteSpace(req?.CredentialName))
                return BadRequest(new { Message = "CredentialName zorunludur." });

            using var os = CreateHostObjectSpace<HostGoogleCredential>();
            var cred = os.CreateObject<HostGoogleCredential>();
            ApplyCredentialFields(os, cred, req);
            os.CommitChanges();

            return CreatedAtAction(nameof(GetGoogleCredential), new { id = cred.Oid }, MapCredential(cred));
        }

        [HttpPut("google-credentials/{id:guid}")]
        public ActionResult<HostGoogleCredentialDto> UpdateGoogleCredential(Guid id, [FromBody] HostGoogleCredentialUpsertRequest req)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (req == null)
                return BadRequest(new { Message = "Geçersiz istek gövdesi." });

            using var os = CreateHostObjectSpace<HostGoogleCredential>();
            var cred = os.GetObjectByKey<HostGoogleCredential>(id);
            if (cred == null) return NotFound();

            ApplyCredentialFields(os, cred, req);
            os.CommitChanges();

            return Ok(MapCredential(cred));
        }

        [HttpPost("google-credentials/{id:guid}/file")]
        [RequestSizeLimit(2 * 1024 * 1024)]
        public ActionResult<HostGoogleCredentialDto> UploadGoogleCredentialFile(Guid id, IFormFile file)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();
            if (file == null || file.Length == 0)
                return BadRequest(new { Message = "Dosya boş." });

            if (!file.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { Message = "Yalnızca .json uzantılı dosya yüklenebilir." });

            using var ms = new MemoryStream();
            file.CopyTo(ms);
            ms.Position = 0;

            try
            {
                using var _ = JsonDocument.Parse(ms);
            }
            catch (JsonException)
            {
                return BadRequest(new { Message = "Geçerli bir JSON dosyası değil." });
            }

            ms.Position = 0;

            using var os = CreateHostObjectSpace<HostGoogleCredential>();
            var cred = os.GetObjectByKey<HostGoogleCredential>(id);
            if (cred == null) return NotFound();

            cred.GoogleDriveKeyFile ??= os.CreateObject<FileData>();
            cred.GoogleDriveKeyFile.LoadFromStream(file.FileName, ms);
            os.CommitChanges();

            return Ok(MapCredential(cred));
        }

        [HttpDelete("google-credentials/{id:guid}")]
        public IActionResult DeleteGoogleCredential(Guid id)
        {
            if (!IsHostAdmin()) return ForbiddenHostOnly();

            using var os = CreateHostObjectSpace<HostGoogleCredential>();
            var cred = os.GetObjectByKey<HostGoogleCredential>(id);
            if (cred == null) return NotFound();

            os.Delete(cred);
            os.CommitChanges();
            return NoContent();
        }

        // ---------------- CONNECTION STRING HELPERS ----------------

        private string GetHostConnectionStringTemplate()
        {
            var conn = _configuration.GetConnectionString("ConnectionString");
            if (!string.IsNullOrWhiteSpace(conn)) return conn;

            conn = _configuration.GetConnectionString("DefaultConnection");
            return !string.IsNullOrWhiteSpace(conn) ? conn : null;
        }

        private bool TryResolveConnectionStringForCreate(
            string tenantName,
            CustomTenantUpsertRequest req,
            out string connectionString,
            out string error,
            out bool isServerConfigError)
        {
            connectionString = null;
            error = null;
            isServerConfigError = false;

            if (!string.IsNullOrWhiteSpace(req.ConnectionString))
            {
                var raw = req.ConnectionString.Trim();
                if (!TryValidateConnectionString(raw, out error))
                    return false;

                connectionString = raw;
                return true;
            }

            string dbName;
            if (!string.IsNullOrWhiteSpace(req.DatabaseName))
            {
                dbName = req.DatabaseName.Trim();
                if (!ValidDatabaseNameRegex.IsMatch(dbName))
                {
                    error = "DatabaseName yalnızca harf, rakam ve alt çizgi (_) içerebilir.";
                    return false;
                }
            }
            else
            {
                dbName = BuildDefaultDatabaseName(tenantName);
                if (dbName == null)
                {
                    error = "Tenant adından geçerli bir veritabanı adı üretilemedi. Lütfen DatabaseName alanını girin.";
                    return false;
                }
            }

            var template = GetHostConnectionStringTemplate();
            if (template == null)
            {
                isServerConfigError = true;
                error = "Host ConnectionString şablonu bulunamadı (ConnectionStrings:ConnectionString).";
                return false;
            }

            return TrySetDatabaseName(template, dbName, out connectionString, out error);
        }

        private bool TryResolveConnectionStringForUpdate(
            string tenantName,
            string currentConnectionString,
            CustomTenantUpsertRequest req,
            out string connectionString,
            out string error,
            out bool isServerConfigError)
        {
            connectionString = currentConnectionString;
            error = null;
            isServerConfigError = false;

            var existing = ParseConnectionInfo(currentConnectionString);

            if (!string.IsNullOrWhiteSpace(req.ConnectionString))
            {
                var raw = req.ConnectionString.Trim();
                if (!TryValidateConnectionString(raw, out error))
                    return false;

                connectionString = raw;
                return true;
            }

            if (!string.IsNullOrWhiteSpace(req.DatabaseName))
            {
                var dbName = req.DatabaseName.Trim();
                if (!ValidDatabaseNameRegex.IsMatch(dbName))
                {
                    error = "DatabaseName yalnızca harf, rakam ve alt çizgi (_) içerebilir.";
                    return false;
                }

                // Form mevcut DatabaseName değerini geri gönderdiyse mevcut bağlantı cümlesine dokunma.
                if (existing.HasConnectionString &&
                    string.Equals(existing.DatabaseName, dbName, StringComparison.OrdinalIgnoreCase))
                {
                    connectionString = currentConnectionString;
                    return true;
                }

                if (existing.HasConnectionString)
                    return TrySetDatabaseName(currentConnectionString, dbName, out connectionString, out error);

                var template = GetHostConnectionStringTemplate();
                if (template == null)
                {
                    isServerConfigError = true;
                    error = "Host ConnectionString şablonu bulunamadı (ConnectionStrings:ConnectionString).";
                    return false;
                }

                return TrySetDatabaseName(template, dbName, out connectionString, out error);
            }

            // İkisi de boş ve tenant'ın halihazırda bir ConnectionString'i varsa koru.
            if (existing.HasConnectionString)
            {
                connectionString = currentConnectionString;
                return true;
            }

            // Mevcut kayıt NULL/boş ise (ör. ilk test kaydı) varsayılan bağlantıyı üret.
            return TryResolveConnectionStringForCreate(tenantName, req, out connectionString, out error, out isServerConfigError);
        }

        private static bool TryValidateConnectionString(string raw, out string error)
        {
            error = null;
            try
            {
                _ = new DbConnectionStringBuilder { ConnectionString = raw };
                return true;
            }
            catch (ArgumentException)
            {
                error = "ConnectionString biçimi geçersiz.";
                return false;
            }
        }

        private static bool TrySetDatabaseName(string baseConnectionString, string databaseName, out string result, out string error)
        {
            result = null;
            error = null;

            try
            {
                var builder = new DbConnectionStringBuilder { ConnectionString = baseConnectionString };
                if (builder.ContainsKey("Database") && !builder.ContainsKey("Initial Catalog"))
                    builder["Database"] = databaseName;
                else
                    builder["Initial Catalog"] = databaseName;

                result = builder.ConnectionString;
                return true;
            }
            catch (ArgumentException)
            {
                error = "ConnectionString biçimi geçersiz.";
                return false;
            }
        }

        private static string BuildDefaultDatabaseName(string tenantName)
        {
            if (string.IsNullOrWhiteSpace(tenantName)) return null;

            var normalized = tenantName.Trim()
                .Replace('ç', 'c').Replace('Ç', 'c')
                .Replace('ğ', 'g').Replace('Ğ', 'g')
                .Replace('ı', 'i').Replace('I', 'i').Replace('İ', 'i')
                .Replace('ö', 'o').Replace('Ö', 'o')
                .Replace('ş', 's').Replace('Ş', 's')
                .Replace('ü', 'u').Replace('Ü', 'u')
                .ToLowerInvariant();

            var slug = Regex.Replace(normalized, @"[^a-z0-9]+", "_").Trim('_');
            if (string.IsNullOrWhiteSpace(slug)) return null;

            var dbName = slug.StartsWith("farosapi_", StringComparison.OrdinalIgnoreCase)
                ? slug
                : $"FarosAPI_{slug}";

            return dbName.Length > 128 ? dbName[..128].TrimEnd('_') : dbName;
        }

        private static (string DatabaseName, string DatabaseServer, bool HasConnectionString) ParseConnectionInfo(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                return (null, null, false);

            try
            {
                var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
                string dbName = null;
                string dbServer = null;

                if (builder.TryGetValue("Initial Catalog", out var ic) && !string.IsNullOrWhiteSpace(ic?.ToString()))
                    dbName = ic.ToString();
                else if (builder.TryGetValue("Database", out var db) && !string.IsNullOrWhiteSpace(db?.ToString()))
                    dbName = db.ToString();

                if (builder.TryGetValue("Data Source", out var ds) && !string.IsNullOrWhiteSpace(ds?.ToString()))
                    dbServer = ds.ToString();
                else if (builder.TryGetValue("Server", out var srv) && !string.IsNullOrWhiteSpace(srv?.ToString()))
                    dbServer = srv.ToString();

                return (dbName, dbServer, true);
            }
            catch (ArgumentException)
            {
                return (null, null, true);
            }
        }

        // ---------------- MAPPERS ----------------

        private static void ApplyTenantFields(
            CustomTenant tenant,
            CustomTenantUpsertRequest req,
            string normalizedBusinessType)
        {
            if (!string.IsNullOrWhiteSpace(req.Name))
                tenant.Name = req.Name.Trim();

            tenant.IsActive = req.IsActive;
            tenant.IsDemo = req.IsDemo;
            tenant.SubscriptionEndsOnUtc = NormalizeUtc(req.SubscriptionEndsOnUtc);
            tenant.BusinessTypeTag = normalizedBusinessType;
            tenant.DefaultLanguage = string.IsNullOrWhiteSpace(req.DefaultLanguage) ? "tr" : req.DefaultLanguage.Trim();
            tenant.TimeZoneId = string.IsNullOrWhiteSpace(req.TimeZoneId) ? "Europe/Istanbul" : req.TimeZoneId.Trim();
            tenant.DriveAutoSync = req.DriveAutoSync;

            // Url verilirse ID setter içinde otomatik çıkar; boşsa doğrudan ID atanır.
            tenant.DriveRootFolderUrl = req.DriveRootFolderUrl?.Trim();
            if (string.IsNullOrWhiteSpace(req.DriveRootFolderUrl) && !string.IsNullOrWhiteSpace(req.DriveRootFolderId))
                tenant.DriveRootFolderId = req.DriveRootFolderId.Trim();
        }

        private static void ApplyCredentialFields(
            IObjectSpace os,
            HostGoogleCredential cred,
            HostGoogleCredentialUpsertRequest req)
        {
            if (!string.IsNullOrWhiteSpace(req.CredentialName))
                cred.CredentialName = req.CredentialName.Trim();

            cred.Tenant = req.TenantId.HasValue
                ? os.GetObjectByKey<CustomTenant>(req.TenantId.Value)
                : null;

            cred.IsDefault = req.IsDefault;
            cred.IsActive = req.IsActive;
            cred.Notes = req.Notes?.Trim();
        }

        private static CustomTenantDto MapTenant(CustomTenant t, DriveRootPresetsCatalog presets)
        {
            var dbInfo = ParseConnectionInfo(t.ConnectionString);

            var businessTypeLabel = string.IsNullOrWhiteSpace(t.BusinessTypeTag)
                ? null
                : presets?.BusinessTypes.FirstOrDefault(
                    b => string.Equals(b.Code, t.BusinessTypeTag, StringComparison.OrdinalIgnoreCase))?.Label
                  ?? t.BusinessTypeTag;

            var driveOpenUrl = !string.IsNullOrWhiteSpace(t.DriveRootFolderUrl)
                ? t.DriveRootFolderUrl.Trim()
                : (!string.IsNullOrWhiteSpace(t.DriveRootFolderId)
                    ? $"https://drive.google.com/drive/folders/{t.DriveRootFolderId.Trim()}"
                    : null);

            return new CustomTenantDto
            {
                Oid = t.Oid,
                Name = t.Name,
                IsActive = t.IsActive,
                IsDemo = t.IsDemo,
                SubscriptionEndsOnUtc = t.SubscriptionEndsOnUtc,
                BusinessTypeTag = t.BusinessTypeTag,
                BusinessTypeLabel = businessTypeLabel,
                DefaultLanguage = t.DefaultLanguage,
                TimeZoneId = t.TimeZoneId,
                DriveRootFolderUrl = t.DriveRootFolderUrl,
                DriveRootFolderId = t.DriveRootFolderId,
                DriveOpenUrl = driveOpenUrl,
                DriveAutoSync = t.DriveAutoSync,
                DatabaseName = dbInfo.DatabaseName,
                DatabaseServer = dbInfo.DatabaseServer,
                HasConnectionString = dbInfo.HasConnectionString,
                ModuleSubscriptions = t.ModuleSubscriptions.Select(MapSubscription).ToList()
            };
        }

        private static TenantModuleSubscriptionDto MapSubscription(TenantModuleSubscription s) => new()
        {
            Oid = s.Oid,
            TenantId = s.Tenant?.Oid ?? Guid.Empty,
            ModuleId = s.Module?.Oid ?? Guid.Empty,
            ModuleCode = s.Module?.Code,
            ModuleName = s.Module?.Name,
            IsActive = s.IsActive
        };

        private static ModuleDefinitionDto MapModule(ModuleDefinition m) => new()
        {
            Oid = m.Oid,
            Code = m.Code,
            Name = m.Name,
            IsActive = m.IsActive,
            SortOrder = m.SortOrder,
            MenuItems = m.MenuItems
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Title)
                .Select(MapMenuItem)
                .ToList()
        };

        private static MenuItemDefinitionDto MapMenuItem(MenuItemDefinition x) => new()
        {
            Oid = x.Oid,
            ModuleId = x.Module?.Oid ?? Guid.Empty,
            Key = x.Key,
            ParentKey = x.ParentKey,
            Title = x.Title,
            RouteKey = x.RouteKey,
            IsVisible = x.IsVisible,
            SortOrder = x.SortOrder
        };

        private static HostGoogleCredentialDto MapCredential(HostGoogleCredential c) => new()
        {
            Oid = c.Oid,
            CredentialName = c.CredentialName,
            TenantId = c.Tenant?.Oid,
            IsDefault = c.IsDefault,
            IsActive = c.IsActive,
            HasFile = c.GoogleDriveKeyFile != null && c.GoogleDriveKeyFile.Size > 0,
            FileName = c.GoogleDriveKeyFile?.FileName,
            FileSize = c.GoogleDriveKeyFile?.Size,
            Notes = c.Notes
        };
    }
}