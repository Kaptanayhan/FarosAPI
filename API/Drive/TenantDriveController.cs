// Path: FarosAPI.WebApi/API/Drive/TenantDriveController.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.MultiTenancy;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.HostAdmin.Host;
using FarosAPI.WebApi.Services.Google;
using Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace FarosAPI.WebApi.API.Drive
{
    [ApiController]
    [Authorize]
    [Route("api/drive")]
    public class TenantDriveController : ControllerBase
    {
        private static readonly DriveRoleOptionDto[] RoleOptions =
        {
            new() { Code = "reader", Label = "Gözlemci" },
            new() { Code = "commenter", Label = "Yorumcu" },
            new() { Code = "writer", Label = "Tam Yetkili" }
        };

        private readonly INonSecuredObjectSpaceFactory _objectSpaceFactory;
        private readonly ITenantProvider _tenantProvider;
        private readonly GoogleDriveService _driveService;
        private readonly ILogger<TenantDriveController> _logger;

        public TenantDriveController(
            INonSecuredObjectSpaceFactory objectSpaceFactory,
            ITenantProvider tenantProvider,
            GoogleDriveService driveService,
            ILogger<TenantDriveController> logger)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _tenantProvider = tenantProvider;
            _driveService = driveService;
            _logger = logger;
        }

        private bool HasTenantContext() => _tenantProvider?.TenantId.HasValue == true;

        private Guid? GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(claim, out var id) ? id : null;
        }

        private static bool IsAdminRole(PermissionPolicyRole r) =>
            r != null && (
                r.IsAdministrative ||
                string.Equals(r.Name, "Administrators", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r.Name, "Admin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r.Name, "TenantAdmin", StringComparison.OrdinalIgnoreCase));

        private bool TryAuthorizeTenantUser(out Guid userId, out bool isTenantAdmin, out ActionResult errorResult)
        {
            userId = Guid.Empty;
            isTenantAdmin = false;
            errorResult = null;

            if (!HasTenantContext())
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

            userId = user.Oid;
            isTenantAdmin = user.Roles.Any(IsAdminRole);
            return true;
        }

        private bool TryAuthorizeTenantAdmin(out Guid adminUserId, out ActionResult errorResult)
        {
            if (!TryAuthorizeTenantUser(out adminUserId, out var isAdmin, out errorResult))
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

        private async Task<IActionResult> RunTenantDriveActionAsync(
            Func<TenantDriveInfo, Task<IActionResult>> action)
        {
            try
            {
                var tenant = _tenantProvider.TenantObject as CustomTenant;
                if (tenant == null || string.IsNullOrWhiteSpace(tenant.DriveRootFolderId))
                {
                    return BadRequest(new
                    {
                        Code = "DRIVE_ROOT_MISSING",
                        Message = "Bu firma için Google Drive kök klasörü henüz tanımlanmamış."
                    });
                }

                var info = new TenantDriveInfo(tenant.DriveRootFolderId.Trim(), tenant.DriveAutoSync);
                _driveService.Initialize(tenant);

                return await action(info);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    Code = "DRIVE_FOLDER_FORBIDDEN",
                    Message = ex.Message
                });
            }
            catch (GoogleApiException ex)
            {
                return StatusCode((int)ex.HttpStatusCode, new
                {
                    Code = "DRIVE_API_ERROR",
                    StatusCode = (int)ex.HttpStatusCode,
                    Message = GoogleDriveService.FormatGoogleApiError(ex)
                });
            }
            catch (Exception ex) when (
                ex is InvalidOperationException ||
                ex is UserFriendlyException ||
                ex is ArgumentException)
            {
                return BadRequest(new { Code = "DRIVE_CONFIG_ERROR", Message = ex.Message });
            }
        }

        private sealed record TenantDriveInfo(string RootFolderId, bool DriveAutoSync);

        // ---------------- ROLLER & KENDİ PROFİLİM ----------------

        [HttpGet("roles")]
        public ActionResult<DriveRoleOptionDto[]> GetRoles()
        {
            if (!TryAuthorizeTenantUser(out _, out _, out var err)) return err;
            return Ok(RoleOptions);
        }

        [HttpGet("me")]
        public ActionResult<DriveUserProfileDto> GetMyProfile()
        {
            if (!TryAuthorizeTenantUser(out var userId, out var isAdmin, out var err)) return err;

            var tenant = _tenantProvider.TenantObject as CustomTenant;
            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<ApplicationUser>();
            var user = os.GetObjectByKey<ApplicationUser>(userId);
            if (user == null) return NotFound();

            return Ok(new DriveUserProfileDto
            {
                UserId = user.Oid,
                UserName = user.UserName,
                Email = user.Email,
                GoogleEmail = user.GoogleEmail,
                IsTenantAdmin = isAdmin,
                HasDriveRoot = tenant != null && !string.IsNullOrWhiteSpace(tenant.DriveRootFolderId),
                DriveAutoSync = tenant?.DriveAutoSync ?? false
            });
        }

        // Kullanıcı yalnızca kendi Email alanını güncelleyebilir; GoogleEmail burada değiştirilemez.
        [HttpPut("me/email")]
        public ActionResult<DriveUserProfileDto> UpdateMyEmail([FromBody] UpdateMyEmailRequest req)
        {
            if (!TryAuthorizeTenantUser(out var userId, out var isAdmin, out var err)) return err;

            if (!TryNormalizeEmail(req?.Email, required: true, out var normalizedEmail, out var emailErr))
                return BadRequest(new { Code = "INVALID_EMAIL", Message = emailErr });

            var tenant = _tenantProvider.TenantObject as CustomTenant;
            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<ApplicationUser>();
            var user = os.GetObjectByKey<ApplicationUser>(userId);
            if (user == null) return NotFound();

            user.Email = normalizedEmail;
            os.CommitChanges();

            return Ok(new DriveUserProfileDto
            {
                UserId = user.Oid,
                UserName = user.UserName,
                Email = user.Email,
                GoogleEmail = user.GoogleEmail,
                IsTenantAdmin = isAdmin,
                HasDriveRoot = tenant != null && !string.IsNullOrWhiteSpace(tenant.DriveRootFolderId),
                DriveAutoSync = tenant?.DriveAutoSync ?? false
            });
        }

        // ---------------- KULLANICI YÖNETİMİ (TENANT ADMIN) ----------------

        [HttpGet("users")]
        public ActionResult<List<DriveTenantUserDto>> GetTenantUsers([FromQuery] bool includeInactive = true)
        {
            if (!TryAuthorizeTenantAdmin(out _, out var err)) return err;

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<ApplicationUser>();
            var users = os.GetObjectsQuery<ApplicationUser>().ToList();
            if (!includeInactive)
                users = users.Where(u => u.IsActive).ToList();

            var counts = os.GetObjectsQuery<UserDriveAccess>()
                .ToList()
                .Where(a => a.IsActive && a.User != null)
                .GroupBy(a => a.User.Oid)
                .ToDictionary(g => g.Key, g => g.Count());

            var list = users
                .OrderByDescending(u => u.IsActive)
                .ThenBy(u => u.UserName, StringComparer.OrdinalIgnoreCase)
                .Select(u => new DriveTenantUserDto
                {
                    UserId = u.Oid,
                    UserName = u.UserName,
                    Email = u.Email,
                    GoogleEmail = u.GoogleEmail,
                    HasGoogleEmail = !string.IsNullOrWhiteSpace(u.GoogleEmail),
                    IsActive = u.IsActive,
                    IsAdmin = u.Roles.Any(IsAdminRole),
                    AssignedFolderCount = counts.TryGetValue(u.Oid, out var c) ? c : 0
                })
                .ToList();

            return Ok(list);
        }

        // Admin kullanıcının zorunlu Email adresini tanımlayabilir/güncelleyebilir.
        [HttpPatch("users/{userId:guid}/email")]
        public ActionResult<DriveTenantUserDto> UpdateUserEmail(Guid userId, [FromBody] UpdateUserEmailRequest req)
        {
            if (!TryAuthorizeTenantAdmin(out _, out var err)) return err;

            if (!TryNormalizeEmail(req?.Email, required: true, out var normalizedEmail, out var emailErr))
                return BadRequest(new { Code = "INVALID_EMAIL", Message = emailErr });

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<ApplicationUser>();
            var user = os.GetObjectByKey<ApplicationUser>(userId);
            if (user == null) return NotFound(new { Code = "USER_NOT_FOUND", Message = "Kullanıcı bulunamadı." });

            user.Email = normalizedEmail;
            os.CommitChanges();

            var assignedCount = os.GetObjectsQuery<UserDriveAccess>()
                .ToList()
                .Count(a => a.IsActive && a.User != null && a.User.Oid == userId);

            return Ok(new DriveTenantUserDto
            {
                UserId = user.Oid,
                UserName = user.UserName,
                Email = user.Email,
                GoogleEmail = user.GoogleEmail,
                HasGoogleEmail = !string.IsNullOrWhiteSpace(user.GoogleEmail),
                IsActive = user.IsActive,
                IsAdmin = user.Roles.Any(IsAdminRole),
                AssignedFolderCount = assignedCount
            });
        }

        // Yalnızca Tenant Admin GoogleEmail atar/değiştirir; değişirse eski Gmail izinlerini iptal edip yenisine taşır.
        [HttpPatch("users/{userId:guid}/google-email")]
        public async Task<IActionResult> UpdateUserGoogleEmail(
            Guid userId,
            [FromBody] UpdateUserGoogleEmailRequest req,
            CancellationToken ct)
        {
            if (!TryAuthorizeTenantAdmin(out _, out var err)) return err;

            if (!TryNormalizeEmail(req?.GoogleEmail, required: false, out var newEmail, out var emailErr))
                return BadRequest(new { Code = "INVALID_GOOGLE_EMAIL", Message = emailErr });

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<ApplicationUser>();
            var user = os.GetObjectByKey<ApplicationUser>(userId);
            if (user == null) return NotFound(new { Code = "USER_NOT_FOUND", Message = "Kullanıcı bulunamadı." });

            if (!string.IsNullOrWhiteSpace(newEmail))
            {
                var duplicate = os.GetObjectsQuery<ApplicationUser>()
                    .ToList()
                    .FirstOrDefault(u => u.Oid != userId &&
                        string.Equals(u.GoogleEmail, newEmail, StringComparison.OrdinalIgnoreCase));
                if (duplicate != null)
                {
                    return Conflict(new
                    {
                        Code = "GOOGLE_EMAIL_IN_USE",
                        Message = $"Bu Google/Gmail adresi zaten '{duplicate.UserName}' kullanıcısına atanmış."
                    });
                }
            }

            var oldEmail = user.GoogleEmail;
            if (string.Equals(oldEmail, newEmail, StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new DriveUserEmailChangeResultDto
                {
                    Success = true,
                    UserId = user.Oid,
                    OldGoogleEmail = oldEmail,
                    NewGoogleEmail = newEmail,
                    Changed = false
                });
            }

            var activeRows = os.GetObjectsQuery<UserDriveAccess>()
                .ToList()
                .Where(a => a.IsActive && a.User != null && a.User.Oid == userId)
                .ToList();

            var result = new DriveUserEmailChangeResultDto
            {
                UserId = user.Oid,
                OldGoogleEmail = oldEmail,
                NewGoogleEmail = newEmail,
                Changed = true
            };

            if (activeRows.Count == 0)
            {
                user.GoogleEmail = newEmail;
                os.CommitChanges();
                result.Success = true;
                return Ok(result);
            }

            var tenant = _tenantProvider.TenantObject as CustomTenant;
            if (tenant == null || string.IsNullOrWhiteSpace(tenant.DriveRootFolderId))
            {
                user.GoogleEmail = newEmail;
                foreach (var row in activeRows)
                {
                    row.SyncStatus = DriveAccessSyncStatus.Pending;
                    row.LastError = "Drive kök klasörü tanımlı olmadığı için izinler güncellenemedi.";
                    row.LastSyncedUtc = DateTime.UtcNow;
                }
                os.CommitChanges();
                result.Success = true;
                return Ok(result);
            }

            try
            {
                _driveService.Initialize(tenant);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Code = "DRIVE_CONFIG_ERROR", Message = ex.Message });
            }

            user.GoogleEmail = newEmail;

            foreach (var row in activeRows)
            {
                var stepItem = new DriveAccessActionItemDto
                {
                    UserId = user.Oid,
                    UserName = user.UserName,
                    FolderId = row.FolderId,
                    FolderName = row.FolderNameSnapshot,
                    Role = row.Role,
                    GoogleEmail = newEmail ?? row.GoogleEmail
                };

                try
                {
                    var oldPermId = await ResolveDirectPermissionIdAsync(row.FolderId, row.GoogleEmail, row.PermissionId, ct);
                    if (!string.IsNullOrWhiteSpace(oldPermId))
                    {
                        var revoked = await _driveService.RevokeAccessByIdAsync(row.FolderId, oldPermId, ct);
                        if (!revoked)
                        {
                            row.SyncStatus = DriveAccessSyncStatus.Error;
                            row.LastError = "Eski Gmail izni kaldırılamadı; yeniden denemek için ilgili klasörü açıp Kaydet'e basın.";
                            row.LastSyncedUtc = DateTime.UtcNow;
                            stepItem.Action = "revoke_old_failed";
                            stepItem.Success = false;
                            stepItem.Message = row.LastError;
                            result.FailedCount++;
                            result.Items.Add(stepItem);
                            continue;
                        }
                    }

                    if (string.IsNullOrWhiteSpace(newEmail))
                    {
                        row.IsActive = false;
                        row.PermissionId = null;
                        row.SyncStatus = DriveAccessSyncStatus.Revoked;
                        row.LastError = null;
                        row.LastSyncedUtc = DateTime.UtcNow;
                        stepItem.Action = "revoked";
                        stepItem.Success = true;
                        stepItem.Message = "Eski Google/Gmail izni kaldırıldı.";
                        result.RevokedCount++;
                        result.Items.Add(stepItem);
                        continue;
                    }

                    var livePerms = await _driveService.ListPermissionsAsync(row.FolderId, ct);
                    var existingDirect = livePerms.FirstOrDefault(p =>
                        !p.Deleted && !p.Inherited &&
                        string.Equals(p.Type, "user", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(p.EmailAddress, newEmail, StringComparison.OrdinalIgnoreCase));

                    var desiredRole = GoogleDriveService.AllowedFolderShareRoles.Contains(row.Role ?? "")
                        ? row.Role
                        : "reader";

                    if (existingDirect != null)
                    {
                        if (!string.Equals(existingDirect.Role, desiredRole, StringComparison.OrdinalIgnoreCase))
                            await _driveService.UpdateAccessRoleAsync(row.FolderId, existingDirect.Id, desiredRole, ct);

                        row.PermissionId = existingDirect.Id;
                    }
                    else
                    {
                        row.PermissionId = await _driveService.GrantFolderShareWithOptionsAsync(
                            row.FolderId, newEmail, desiredRole, sendNotificationEmail: false, ct);
                    }

                    row.GoogleEmail = newEmail;
                    row.Role = desiredRole;
                    row.SyncStatus = DriveAccessSyncStatus.Synced;
                    row.LastError = null;
                    row.LastSyncedUtc = DateTime.UtcNow;

                    stepItem.Action = "migrated";
                    stepItem.Success = true;
                    stepItem.Message = $"İzin '{newEmail}' adresine taşındı.";
                    result.MigratedCount++;
                }
                catch (GoogleApiException ex)
                {
                    var msg = GoogleDriveService.FormatGoogleApiError(ex);
                    row.GoogleEmail = newEmail;
                    row.PermissionId = null;
                    row.SyncStatus = DriveAccessSyncStatus.Error;
                    row.LastError = msg;
                    row.LastSyncedUtc = DateTime.UtcNow;

                    stepItem.Action = "migrate_failed";
                    stepItem.Success = false;
                    stepItem.Message = msg;
                    result.FailedCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "GoogleEmail taşıma hatası. UserId: {UserId}, FolderId: {FolderId}", userId, row.FolderId);
                    row.SyncStatus = DriveAccessSyncStatus.Error;
                    row.LastError = ex.Message;
                    row.LastSyncedUtc = DateTime.UtcNow;

                    stepItem.Action = "migrate_failed";
                    stepItem.Success = false;
                    stepItem.Message = ex.Message;
                    result.FailedCount++;
                }

                result.Items.Add(stepItem);
            }

            os.CommitChanges();
            result.Success = result.FailedCount == 0;
            return Ok(result);
        }

        // Kullanıcı pasife alınırsa (IsActive = false) tüm Drive klasör izinleri otomatik iptal edilir.
        [HttpPatch("users/{userId:guid}/status")]
        public async Task<IActionResult> UpdateUserStatus(
            Guid userId,
            [FromBody] UpdateUserStatusRequest req,
            CancellationToken ct)
        {
            if (!TryAuthorizeTenantAdmin(out var adminUserId, out var err)) return err;
            if (req == null) return BadRequest(new { Message = "Geçersiz istek gövdesi." });

            if (!req.IsActive && userId == adminUserId)
                return BadRequest(new { Code = "CANNOT_DEACTIVATE_SELF", Message = "Kendi admin hesabınızı pasife alamazsınız." });

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<ApplicationUser>();
            var user = os.GetObjectByKey<ApplicationUser>(userId);
            if (user == null) return NotFound(new { Code = "USER_NOT_FOUND", Message = "Kullanıcı bulunamadı." });

            user.IsActive = req.IsActive;
            var result = new DriveUserStatusChangeResultDto
            {
                Success = true,
                UserId = user.Oid,
                IsActive = user.IsActive
            };

            if (!req.IsActive)
            {
                var activeRows = os.GetObjectsQuery<UserDriveAccess>()
                    .ToList()
                    .Where(a => a.IsActive && a.User != null && a.User.Oid == userId)
                    .ToList();

                if (activeRows.Count > 0)
                {
                    var tenant = _tenantProvider.TenantObject as CustomTenant;
                    if (tenant != null && !string.IsNullOrWhiteSpace(tenant.DriveRootFolderId))
                    {
                        try
                        {
                            _driveService.Initialize(tenant);
                        }
                        catch (Exception ex)
                        {
                            os.CommitChanges();
                            result.Success = false;
                            result.FailedCount = activeRows.Count;
                            result.Items.Add(new DriveAccessActionItemDto
                            {
                                UserId = user.Oid,
                                UserName = user.UserName,
                                Action = "revoke_failed",
                                Success = false,
                                Message = $"Kullanıcı pasife alındı ancak Drive başlatılamadı: {ex.Message}"
                            });
                            return Ok(result);
                        }

                        foreach (var row in activeRows)
                        {
                            var stepItem = new DriveAccessActionItemDto
                            {
                                UserId = user.Oid,
                                UserName = user.UserName,
                                GoogleEmail = row.GoogleEmail,
                                FolderId = row.FolderId,
                                FolderName = row.FolderNameSnapshot,
                                Role = row.Role
                            };

                            try
                            {
                                var permId = await ResolveDirectPermissionIdAsync(row.FolderId, row.GoogleEmail, row.PermissionId, ct);
                                if (!string.IsNullOrWhiteSpace(permId))
                                {
                                    var revoked = await _driveService.RevokeAccessByIdAsync(row.FolderId, permId, ct);
                                    if (!revoked)
                                    {
                                        row.SyncStatus = DriveAccessSyncStatus.Error;
                                        row.LastError = "Kullanıcı pasife alındı ancak Drive izni kaldırılamadı.";
                                        row.LastSyncedUtc = DateTime.UtcNow;
                                        stepItem.Action = "revoke_failed";
                                        stepItem.Success = false;
                                        stepItem.Message = row.LastError;
                                        result.FailedCount++;
                                        result.Items.Add(stepItem);
                                        continue;
                                    }
                                }

                                row.IsActive = false;
                                row.PermissionId = null;
                                row.SyncStatus = DriveAccessSyncStatus.Revoked;
                                row.LastError = null;
                                row.LastSyncedUtc = DateTime.UtcNow;
                                stepItem.Action = "revoked";
                                stepItem.Success = true;
                                stepItem.Message = "Drive izni kaldırıldı.";
                                result.RevokedCount++;
                            }
                            catch (GoogleApiException ex)
                            {
                                var msg = GoogleDriveService.FormatGoogleApiError(ex);
                                row.SyncStatus = DriveAccessSyncStatus.Error;
                                row.LastError = msg;
                                row.LastSyncedUtc = DateTime.UtcNow;
                                stepItem.Action = "revoke_failed";
                                stepItem.Success = false;
                                stepItem.Message = msg;
                                result.FailedCount++;
                            }

                            result.Items.Add(stepItem);
                        }
                    }
                }
            }

            os.CommitChanges();
            result.Success = result.FailedCount == 0;
            return Ok(result);
        }

        // ---------------- ANA KLASÖRLER & KLASÖR BAZLI PAYLAŞIM ----------------

        [HttpGet("root-folders")]
        public async Task<IActionResult> GetRootFolders(CancellationToken ct)
        {
            if (!TryAuthorizeTenantAdmin(out _, out var err)) return err;

            return await RunTenantDriveActionAsync(async _ =>
            {
                var folders = await _driveService.GetTopLevelFoldersAsync(ct);

                using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<UserDriveAccess>();
                var counts = os.GetObjectsQuery<UserDriveAccess>()
                    .ToList()
                    .Where(a => a.IsActive && !string.IsNullOrWhiteSpace(a.FolderId))
                    .GroupBy(a => a.FolderId, StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

                var result = folders.Select(f =>
                {
                    string presetKey = null;
                    if (f.AppProperties != null && f.AppProperties.TryGetValue("farosPresetKey", out var pk))
                        presetKey = pk;

                    return new DriveRootFolderDto
                    {
                        Id = f.Id,
                        Name = f.Name,
                        WebViewLink = f.WebViewLink,
                        PresetKey = presetKey,
                        IsSystemFolder = !string.IsNullOrWhiteSpace(presetKey),
                        IsSystemTemp = string.Equals(presetKey, "TEMP", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(f.Name, "TEMP", StringComparison.OrdinalIgnoreCase),
                        AssignedUserCount = counts.TryGetValue(f.Id, out var c) ? c : 0
                    };
                }).ToList();

                return Ok(result);
            });
        }

        [HttpGet("folders/{folderId}/access")]
        public async Task<IActionResult> GetFolderAccess(string folderId, CancellationToken ct)
        {
            if (!TryAuthorizeTenantAdmin(out _, out var err)) return err;

            return await RunTenantDriveActionAsync(async info =>
            {
                var folder = await _driveService.EnsureDirectChildFolderOfRootAsync(folderId, ct);
                var livePermissions = (await _driveService.ListPermissionsAsync(folder.Id, ct))
                    .Where(p => !p.Deleted)
                    .ToList();

                var (directByEmail, inheritedByEmail) = BuildUserPermissionMaps(livePermissions);
                var saEmail = _driveService.ServiceAccountEmail;

                using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<UserDriveAccess>();
                var dbRows = os.GetObjectsQuery<UserDriveAccess>()
                    .ToList()
                    .Where(a => a.IsActive && string.Equals(a.FolderId, folder.Id, StringComparison.Ordinal) && a.User != null)
                    .ToList();

                var matchedPermissionIds = new HashSet<string>(StringComparer.Ordinal);
                var assignedUsers = new List<FolderPermissionUserDto>();

                foreach (var row in dbRows.OrderBy(r => r.User.UserName, StringComparer.OrdinalIgnoreCase))
                {
                    var emailKey = row.GoogleEmail?.Trim().ToLowerInvariant();
                    DrivePermissionDetailItem direct = null;
                    DrivePermissionDetailItem inherited = null;

                    if (!string.IsNullOrWhiteSpace(emailKey))
                    {
                        directByEmail.TryGetValue(emailKey, out direct);
                        inheritedByEmail.TryGetValue(emailKey, out inherited);
                    }

                    if (direct != null && !string.IsNullOrWhiteSpace(direct.Id))
                        matchedPermissionIds.Add(direct.Id);

                    bool inDrive = direct != null || inherited != null;
                    var effectiveStatus = row.SyncStatus.ToString();
                    if (row.SyncStatus == DriveAccessSyncStatus.Synced && !inDrive)
                        effectiveStatus = DriveAccessSyncStatus.MissingInDrive.ToString();

                    assignedUsers.Add(new FolderPermissionUserDto
                    {
                        UserId = row.User.Oid,
                        UserName = row.User.UserName,
                        Email = row.User.Email,
                        GoogleEmail = row.GoogleEmail ?? row.User.GoogleEmail,
                        IsUserActive = row.User.IsActive,
                        Role = row.Role,
                        RoleLabel = MapRoleLabel(row.Role),
                        PermissionId = direct?.Id ?? row.PermissionId,
                        InDrive = inDrive,
                        LiveRole = direct?.Role ?? inherited?.Role,
                        Inherited = inherited != null,
                        InheritedRole = inherited?.Role,
                        SyncStatus = effectiveStatus,
                        LastError = row.LastError,
                        LastSyncedUtc = row.LastSyncedUtc
                    });
                }

                var externalPermissions = livePermissions
                    .Where(p => string.IsNullOrWhiteSpace(p.Id) || !matchedPermissionIds.Contains(p.Id))
                    .Select(p =>
                    {
                        bool isSa = !string.IsNullOrWhiteSpace(saEmail) &&
                                    !string.IsNullOrWhiteSpace(p.EmailAddress) &&
                                    string.Equals(p.EmailAddress, saEmail, StringComparison.OrdinalIgnoreCase);

                        return new ExternalDrivePermissionDto
                        {
                            PermissionId = p.Id,
                            Type = p.Type,
                            EmailAddress = p.EmailAddress,
                            DisplayName = p.DisplayName ?? p.EmailAddress ?? p.Type,
                            Role = p.Role,
                            RoleLabel = MapRoleLabel(p.Role),
                            Inherited = p.Inherited,
                            InheritedFrom = p.InheritedFrom,
                            IsServiceAccount = isSa,
                            IsLocked = p.Inherited || isSa
                        };
                    })
                    .OrderByDescending(e => e.IsServiceAccount)
                    .ThenByDescending(e => e.Inherited)
                    .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                string presetKey = null;
                if (folder.AppProperties != null && folder.AppProperties.TryGetValue("farosPresetKey", out var pk))
                    presetKey = pk;

                return Ok(new FolderAccessDetailDto
                {
                    FolderId = folder.Id,
                    FolderName = folder.Name,
                    WebViewLink = folder.WebViewLink,
                    PresetKey = presetKey,
                    IsSystemTemp = string.Equals(presetKey, "TEMP", StringComparison.OrdinalIgnoreCase) ||
                                   string.Equals(folder.Name, "TEMP", StringComparison.OrdinalIgnoreCase),
                    DriveAutoSync = info.DriveAutoSync,
                    AssignedUsers = assignedUsers,
                    ExternalPermissions = externalPermissions
                });
            });
        }

        // Seçili klasör için çoklu kullanıcı + rol kaydet (Delta foreach: sadece değişene Drive isteği atar)
        [HttpPut("folders/{folderId}/access")]
        public async Task<IActionResult> SaveFolderAccess(
            string folderId,
            [FromBody] SaveFolderAccessRequest req,
            CancellationToken ct)
        {
            if (!TryAuthorizeTenantAdmin(out _, out var err)) return err;
            if (req == null || req.Users == null)
                return BadRequest(new { Message = "Users listesi zorunludur." });

            var desiredByUser = new Dictionary<Guid, string>();
            foreach (var item in req.Users)
            {
                if (item == null || item.UserId == Guid.Empty)
                    return BadRequest(new { Message = "Geçersiz UserId değeri." });

                var role = string.IsNullOrWhiteSpace(item.Role) ? "reader" : item.Role.Trim().ToLowerInvariant();
                if (!GoogleDriveService.AllowedFolderShareRoles.Contains(role))
                {
                    return BadRequest(new
                    {
                        Code = "INVALID_DRIVE_ROLE",
                        Message = $"Geçersiz rol: '{item.Role}'. Geçerli değerler: reader, commenter, writer."
                    });
                }

                if (!desiredByUser.TryAdd(item.UserId, role))
                {
                    return BadRequest(new
                    {
                        Code = "DUPLICATE_USER",
                        Message = $"Aynı kullanıcı birden fazla kez gönderildi: {item.UserId}"
                    });
                }
            }

            return await RunTenantDriveActionAsync(async _ =>
            {
                var folder = await _driveService.EnsureDirectChildFolderOfRootAsync(folderId, ct);
                var livePermissions = (await _driveService.ListPermissionsAsync(folder.Id, ct))
                    .Where(p => !p.Deleted)
                    .ToList();

                var (directByEmail, inheritedByEmail) = BuildUserPermissionMaps(livePermissions);
                var saEmail = _driveService.ServiceAccountEmail;

                using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<UserDriveAccess>();
                var allUsers = os.GetObjectsQuery<ApplicationUser>()
                    .ToList()
                    .ToDictionary(u => u.Oid);

                var existingByUser = os.GetObjectsQuery<UserDriveAccess>()
                    .ToList()
                    .Where(a => string.Equals(a.FolderId, folder.Id, StringComparison.Ordinal) && a.User != null)
                    .OrderByDescending(a => a.IsActive)
                    .ThenByDescending(a => a.LastSyncedUtc ?? DateTime.MinValue)
                    .GroupBy(a => a.User.Oid)
                    .ToDictionary(g => g.Key, g => g.First());

                var result = new DriveAccessBatchResultDto
                {
                    FolderId = folder.Id,
                    FolderName = folder.Name
                };

                // 1) ÇIKARILAN KULLANICILAR (Revoke)
                var removedRows = existingByUser.Values
                    .Where(r => r.IsActive && !desiredByUser.ContainsKey(r.User.Oid))
                    .ToList();

                foreach (var row in removedRows)
                {
                    var item = new DriveAccessActionItemDto
                    {
                        UserId = row.User.Oid,
                        UserName = row.User.UserName,
                        GoogleEmail = row.GoogleEmail,
                        FolderId = folder.Id,
                        FolderName = folder.Name,
                        Role = row.Role
                    };

                    if (!string.IsNullOrWhiteSpace(saEmail) &&
                        string.Equals(row.GoogleEmail, saEmail, StringComparison.OrdinalIgnoreCase))
                    {
                        item.Action = "skipped_service_account";
                        item.Success = true;
                        item.Message = "Servis hesabı izni kilitlidir.";
                        result.UnchangedCount++;
                        result.Items.Add(item);
                        continue;
                    }

                    var emailKey = row.GoogleEmail?.Trim().ToLowerInvariant();
                    DrivePermissionDetailItem direct = null;
                    DrivePermissionDetailItem inherited = null;
                    if (!string.IsNullOrWhiteSpace(emailKey))
                    {
                        directByEmail.TryGetValue(emailKey, out direct);
                        inheritedByEmail.TryGetValue(emailKey, out inherited);
                    }

                    var permIdToRevoke = direct?.Id;
                    if (string.IsNullOrWhiteSpace(permIdToRevoke) &&
                        !string.IsNullOrWhiteSpace(row.PermissionId) &&
                        (inherited == null || !string.Equals(row.PermissionId, inherited.Id, StringComparison.Ordinal)))
                    {
                        permIdToRevoke = row.PermissionId;
                    }

                    if (!string.IsNullOrWhiteSpace(permIdToRevoke))
                    {
                        var revoked = await _driveService.RevokeAccessByIdAsync(folder.Id, permIdToRevoke, ct);
                        if (!revoked)
                        {
                            row.SyncStatus = DriveAccessSyncStatus.Error;
                            row.LastError = "Google Drive izni kaldırılamadı.";
                            row.LastSyncedUtc = DateTime.UtcNow;
                            item.Action = "revoke_failed";
                            item.Success = false;
                            item.Message = row.LastError;
                            result.FailedCount++;
                            result.Items.Add(item);
                            continue;
                        }
                    }

                    row.IsActive = false;
                    row.PermissionId = null;
                    row.SyncStatus = DriveAccessSyncStatus.Revoked;
                    row.LastSyncedUtc = DateTime.UtcNow;

                    if (inherited != null)
                    {
                        row.LastError = null;
                        item.Action = "revoked_inherited_remains";
                        item.Message = $"Doğrudan izin kaldırıldı; Ortak Drive kalıtsal '{inherited.Role}' erişimi devam ediyor.";
                    }
                    else
                    {
                        row.LastError = null;
                        item.Action = "revoked";
                        item.Message = "Erişim kaldırıldı.";
                    }

                    item.Success = true;
                    result.RevokedCount++;
                    result.Items.Add(item);
                }

                // 2) SEÇİLİ KULLANICILAR (Grant / Update / Unchanged)
                foreach (var kv in desiredByUser)
                {
                    var targetUserId = kv.Key;
                    var desiredRole = kv.Value;

                    var item = new DriveAccessActionItemDto
                    {
                        UserId = targetUserId,
                        FolderId = folder.Id,
                        FolderName = folder.Name,
                        Role = desiredRole
                    };

                    if (!allUsers.TryGetValue(targetUserId, out var user))
                    {
                        item.Action = "failed";
                        item.Success = false;
                        item.Message = "Kullanıcı bulunamadı.";
                        result.FailedCount++;
                        result.Items.Add(item);
                        continue;
                    }

                    item.UserName = user.UserName;
                    item.GoogleEmail = user.GoogleEmail;

                    if (!user.IsActive)
                    {
                        item.Action = "failed";
                        item.Success = false;
                        item.Message = "Pasif kullanıcıya Drive erişimi verilemez.";
                        result.FailedCount++;
                        result.Items.Add(item);
                        continue;
                    }

                    var googleEmail = user.GoogleEmail?.Trim().ToLowerInvariant();
                    if (string.IsNullOrWhiteSpace(googleEmail))
                    {
                        item.Action = "failed";
                        item.Success = false;
                        item.Message = "Kullanıcının GoogleEmail (Gmail) adresi tanımlı değil.";
                        result.FailedCount++;
                        result.Items.Add(item);
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(saEmail) &&
                        string.Equals(googleEmail, saEmail, StringComparison.OrdinalIgnoreCase))
                    {
                        item.Action = "skipped_service_account";
                        item.Success = true;
                        item.Message = "Servis hesabına ayrıca izin tanımlanamaz.";
                        result.UnchangedCount++;
                        result.Items.Add(item);
                        continue;
                    }

                    existingByUser.TryGetValue(targetUserId, out var row);

                    if (row != null && row.IsActive &&
                        !string.IsNullOrWhiteSpace(row.GoogleEmail) &&
                        !string.Equals(row.GoogleEmail, googleEmail, StringComparison.OrdinalIgnoreCase))
                    {
                        var oldEmailKey = row.GoogleEmail.Trim().ToLowerInvariant();
                        directByEmail.TryGetValue(oldEmailKey, out var oldDirect);
                        var oldPermId = oldDirect?.Id ?? row.PermissionId;
                        if (!string.IsNullOrWhiteSpace(oldPermId))
                        {
                            var oldRevoked = await _driveService.RevokeAccessByIdAsync(folder.Id, oldPermId, ct);
                            if (!oldRevoked)
                            {
                                row.SyncStatus = DriveAccessSyncStatus.Error;
                                row.LastError = $"Eski Gmail ({row.GoogleEmail}) izni kaldırılamadığı için yeni izin uygulanamadı.";
                                row.LastSyncedUtc = DateTime.UtcNow;
                                item.Action = "revoke_old_failed";
                                item.Success = false;
                                item.Message = row.LastError;
                                result.FailedCount++;
                                result.Items.Add(item);
                                continue;
                            }
                        }

                        row.PermissionId = null;
                        row.GoogleEmail = googleEmail;
                    }

                    directByEmail.TryGetValue(googleEmail, out var liveDirect);
                    inheritedByEmail.TryGetValue(googleEmail, out var liveInherited);

                    try
                    {
                        bool isNewOrReactivated = row == null || !row.IsActive;

                        if (liveDirect != null)
                        {
                            bool roleMatches = string.Equals(liveDirect.Role, desiredRole, StringComparison.OrdinalIgnoreCase);
                            if (!roleMatches)
                            {
                                await _driveService.UpdateAccessRoleAsync(folder.Id, liveDirect.Id, desiredRole, ct);
                            }

                            row = EnsureRow(os, row, user, folder, googleEmail, desiredRole, liveDirect.Id);
                            row.LastError = liveInherited != null && GetRoleRank(liveInherited.Role) > GetRoleRank(desiredRole)
                                ? $"Ortak Drive üzerinden kalıtsal '{liveInherited.Role}' erişimi daha yüksek."
                                : null;

                            if (!roleMatches)
                            {
                                item.Action = "updated";
                                item.Message = $"Rol '{MapRoleLabel(desiredRole)}' olarak güncellendi.";
                                result.UpdatedCount++;
                            }
                            else if (isNewOrReactivated)
                            {
                                item.Action = "attached_existing";
                                item.Message = "Drive'daki mevcut izin eşleştirildi.";
                                result.UnchangedCount++;
                            }
                            else
                            {
                                item.Action = "unchanged";
                                item.Message = "Değişiklik yok.";
                                result.UnchangedCount++;
                            }

                            item.Success = true;
                        }
                        else if (liveInherited != null && GetRoleRank(liveInherited.Role) >= GetRoleRank(desiredRole))
                        {
                            row = EnsureRow(os, row, user, folder, googleEmail, desiredRole, permissionId: null);
                            row.LastError = GetRoleRank(liveInherited.Role) > GetRoleRank(desiredRole)
                                ? $"Ortak Drive üzerinden kalıtsal '{liveInherited.Role}' yetkisi bulunduğu için '{desiredRole}' olarak kısıtlanamaz."
                                : $"Ortak Drive üzerinden kalıtsal '{liveInherited.Role}' erişimi mevcut.";

                            item.Action = "covered_by_inherited";
                            item.Success = true;
                            item.Message = row.LastError;
                            result.UnchangedCount++;
                        }
                        else
                        {
                            var newPermId = await _driveService.GrantFolderShareWithOptionsAsync(
                                folder.Id, googleEmail, desiredRole, req.SendNotificationEmail, ct);

                            row = EnsureRow(os, row, user, folder, googleEmail, desiredRole, newPermId);
                            row.LastError = null;

                            item.Action = "granted";
                            item.Success = true;
                            item.Message = $"'{MapRoleLabel(desiredRole)}' yetkisi verildi.";
                            result.GrantedCount++;
                        }
                    }
                    catch (GoogleApiException ex)
                    {
                        var msg = GoogleDriveService.FormatGoogleApiError(ex);
                        row = EnsureRow(os, row, user, folder, googleEmail, desiredRole, permissionId: null);
                        row.SyncStatus = DriveAccessSyncStatus.Error;
                        row.LastError = msg;

                        item.Action = "failed";
                        item.Success = false;
                        item.Message = msg;
                        result.FailedCount++;
                    }

                    result.Items.Add(item);
                }

                os.CommitChanges();
                result.Success = result.FailedCount == 0;
                return Ok(result);
            });
        }

        // Tüm aktif UserDriveAccess kayıtlarını canlı Drive izinleriyle karşılaştırıp SyncStatus güncelle
        [HttpPost("permissions/sync")]
        public async Task<IActionResult> SyncAllPermissions(CancellationToken ct)
        {
            if (!TryAuthorizeTenantAdmin(out _, out var err)) return err;

            return await RunTenantDriveActionAsync(async _ =>
            {
                using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<UserDriveAccess>();
                var activeRows = os.GetObjectsQuery<UserDriveAccess>()
                    .ToList()
                    .Where(a => a.IsActive && !string.IsNullOrWhiteSpace(a.FolderId) && a.User != null)
                    .ToList();

                var result = new DriveSyncAllResultDto();
                var grouped = activeRows.GroupBy(a => a.FolderId, StringComparer.Ordinal);

                foreach (var group in grouped)
                {
                    var folderId = group.Key;
                    GoogleDriveItemResult folderMeta;
                    List<DrivePermissionDetailItem> livePerms;

                    try
                    {
                        folderMeta = await _driveService.EnsureDirectChildFolderOfRootAsync(folderId, ct);
                        livePerms = (await _driveService.ListPermissionsAsync(folderId, ct))
                            .Where(p => !p.Deleted)
                            .ToList();
                    }
                    catch (Exception ex) when (ex is GoogleApiException || ex is InvalidOperationException || ex is UnauthorizedAccessException)
                    {
                        var msg = ex is GoogleApiException gex ? GoogleDriveService.FormatGoogleApiError(gex) : ex.Message;
                        foreach (var row in group)
                        {
                            row.SyncStatus = DriveAccessSyncStatus.Error;
                            row.LastError = msg;
                            row.LastSyncedUtc = DateTime.UtcNow;
                            result.CheckedCount++;
                            result.ErrorCount++;
                            result.Items.Add(new DriveAccessActionItemDto
                            {
                                UserId = row.User.Oid,
                                UserName = row.User.UserName,
                                GoogleEmail = row.GoogleEmail,
                                FolderId = folderId,
                                FolderName = row.FolderNameSnapshot,
                                Role = row.Role,
                                Action = "error",
                                Success = false,
                                Message = msg
                            });
                        }
                        continue;
                    }

                    var (directByEmail, inheritedByEmail) = BuildUserPermissionMaps(livePerms);

                    foreach (var row in group)
                    {
                        result.CheckedCount++;
                        row.FolderNameSnapshot = folderMeta.Name;
                        row.LastSyncedUtc = DateTime.UtcNow;

                        var emailKey = row.GoogleEmail?.Trim().ToLowerInvariant();
                        DrivePermissionDetailItem direct = null;
                        DrivePermissionDetailItem inherited = null;
                        if (!string.IsNullOrWhiteSpace(emailKey))
                        {
                            directByEmail.TryGetValue(emailKey, out direct);
                            inheritedByEmail.TryGetValue(emailKey, out inherited);
                        }

                        if (direct != null)
                        {
                            row.PermissionId = direct.Id;
                            if (!string.Equals(direct.Role, row.Role, StringComparison.OrdinalIgnoreCase))
                            {
                                row.SyncStatus = DriveAccessSyncStatus.Error;
                                row.LastError = $"Drive'da farklı rol tespit edildi ({direct.Role}); beklenen: {row.Role}.";
                                result.ErrorCount++;
                                result.Items.Add(new DriveAccessActionItemDto
                                {
                                    UserId = row.User.Oid,
                                    UserName = row.User.UserName,
                                    GoogleEmail = row.GoogleEmail,
                                    FolderId = folderId,
                                    FolderName = folderMeta.Name,
                                    Role = row.Role,
                                    Action = "role_mismatch",
                                    Success = false,
                                    Message = row.LastError
                                });
                            }
                            else
                            {
                                row.SyncStatus = DriveAccessSyncStatus.Synced;
                                row.LastError = null;
                                result.SyncedCount++;
                            }
                        }
                        else if (inherited != null)
                        {
                            row.PermissionId = null;
                            row.SyncStatus = DriveAccessSyncStatus.Synced;
                            row.LastError = $"Ortak Drive üzerinden kalıtsal '{inherited.Role}' erişimi mevcut.";
                            result.SyncedCount++;
                        }
                        else
                        {
                            row.PermissionId = null;
                            row.SyncStatus = DriveAccessSyncStatus.MissingInDrive;
                            row.LastError = "Drive üzerinde bu izin artık bulunmuyor.";
                            result.MissingCount++;
                            result.Items.Add(new DriveAccessActionItemDto
                            {
                                UserId = row.User.Oid,
                                UserName = row.User.UserName,
                                GoogleEmail = row.GoogleEmail,
                                FolderId = folderId,
                                FolderName = folderMeta.Name,
                                Role = row.Role,
                                Action = "missing_in_drive",
                                Success = false,
                                Message = row.LastError
                            });
                        }
                    }
                }

                os.CommitChanges();
                result.Success = result.MissingCount == 0 && result.ErrorCount == 0;
                return Ok(result);
            });
        }

        // ---------------- YARDIMCI METOTLAR ----------------

        private async Task<string> ResolveDirectPermissionIdAsync(
            string folderId,
            string email,
            string storedPermissionId,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(email))
                return storedPermissionId;

            try
            {
                var livePerms = await _driveService.ListPermissionsAsync(folderId, ct);
                var direct = livePerms.FirstOrDefault(p =>
                    !p.Deleted && !p.Inherited &&
                    string.Equals(p.Type, "user", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(p.EmailAddress, email, StringComparison.OrdinalIgnoreCase));

                return direct?.Id;
            }
            catch (GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        private static UserDriveAccess EnsureRow(
            IObjectSpace os,
            UserDriveAccess existing,
            ApplicationUser user,
            GoogleDriveItemResult folder,
            string googleEmail,
            string role,
            string permissionId)
        {
            var row = existing ?? os.CreateObject<UserDriveAccess>();
            row.User = user;
            row.FolderId = folder.Id;
            row.FolderNameSnapshot = folder.Name;
            row.GoogleEmail = googleEmail;
            row.Role = role;
            row.PermissionId = permissionId;
            row.IsActive = true;
            row.SyncStatus = DriveAccessSyncStatus.Synced;
            row.LastSyncedUtc = DateTime.UtcNow;
            return row;
        }

        private static (Dictionary<string, DrivePermissionDetailItem> Direct, Dictionary<string, DrivePermissionDetailItem> Inherited)
            BuildUserPermissionMaps(IEnumerable<DrivePermissionDetailItem> permissions)
        {
            var direct = new Dictionary<string, DrivePermissionDetailItem>(StringComparer.OrdinalIgnoreCase);
            var inherited = new Dictionary<string, DrivePermissionDetailItem>(StringComparer.OrdinalIgnoreCase);

            foreach (var p in permissions)
            {
                if (p.Deleted || !string.Equals(p.Type, "user", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.IsNullOrWhiteSpace(p.EmailAddress)) continue;

                var key = p.EmailAddress.Trim().ToLowerInvariant();
                var target = p.Inherited ? inherited : direct;

                if (!target.TryGetValue(key, out var existing) || GetRoleRank(p.Role) > GetRoleRank(existing.Role))
                    target[key] = p;
            }

            return (direct, inherited);
        }

        private static int GetRoleRank(string role) => role?.ToLowerInvariant() switch
        {
            "organizer" => 5,
            "fileorganizer" => 4,
            "writer" => 3,
            "commenter" => 2,
            "reader" => 1,
            _ => 0
        };

        private static string MapRoleLabel(string role) => role?.ToLowerInvariant() switch
        {
            "reader" => "Gözlemci",
            "commenter" => "Yorumcu",
            "writer" => "Tam Yetkili",
            "fileorganizer" => "İçerik Yöneticisi",
            "organizer" => "Yönetici",
            _ => role
        };

        private static bool TryNormalizeEmail(string raw, bool required, out string normalized, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(raw))
            {
                normalized = null;
                if (required)
                {
                    error = "E-posta adresi zorunludur.";
                    return false;
                }
                return true;
            }

            var trimmed = raw.Trim().ToLowerInvariant();
            if (trimmed.Contains(' ') || trimmed.Length > 256)
            {
                normalized = null;
                error = "Geçerli bir e-posta adresi girin.";
                return false;
            }

            try
            {
                var addr = new MailAddress(trimmed);
                if (!string.Equals(addr.Address, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    !addr.Host.Contains('.') ||
                    addr.Host.StartsWith('.') ||
                    addr.Host.EndsWith('.'))
                {
                    normalized = null;
                    error = "Geçerli bir e-posta adresi girin.";
                    return false;
                }

                normalized = trimmed;
                return true;
            }
            catch
            {
                normalized = null;
                error = "Geçerli bir e-posta adresi girin.";
                return false;
            }
        }
    }
}