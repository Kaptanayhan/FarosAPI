// Path: FarosAPI.WebApi/API/Drive/TenantDriveDtos.cs
using System;
using System.Collections.Generic;

namespace FarosAPI.WebApi.API.Drive
{
    public sealed class DriveRoleOptionDto
    {
        public string Code { get; set; }
        public string Label { get; set; }
    }

    public sealed class DriveUserProfileDto
    {
        public Guid UserId { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public string GoogleEmail { get; set; }
        public bool IsTenantAdmin { get; set; }
        public bool HasDriveRoot { get; set; }
        public bool DriveAutoSync { get; set; }
    }

    // Normal kullanıcının yalnızca kendi Email alanını güncellemesi için (GoogleEmail burada bilerek yok).
    public sealed class UpdateMyEmailRequest
    {
        public string Email { get; set; }
    }

    public sealed class UpdateUserEmailRequest
    {
        public string Email { get; set; }
    }

    public sealed class UpdateUserGoogleEmailRequest
    {
        public string GoogleEmail { get; set; }
    }

    public sealed class UpdateUserStatusRequest
    {
        public bool IsActive { get; set; }
    }

    public sealed class DriveTenantUserDto
    {
        public Guid UserId { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public string GoogleEmail { get; set; }
        public bool HasGoogleEmail { get; set; }
        public bool IsActive { get; set; }
        public bool IsAdmin { get; set; }
        public int AssignedFolderCount { get; set; }
    }

    public sealed class DriveRootFolderDto
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string WebViewLink { get; set; }
        public string PresetKey { get; set; }
        public bool IsSystemFolder { get; set; }
        public bool IsSystemTemp { get; set; }
        public int AssignedUserCount { get; set; }
    }

    public sealed class FolderPermissionUserDto
    {
        public Guid UserId { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public string GoogleEmail { get; set; }
        public bool IsUserActive { get; set; }
        public string Role { get; set; }
        public string RoleLabel { get; set; }
        public string PermissionId { get; set; }
        public bool InDrive { get; set; }
        public string LiveRole { get; set; }
        public bool Inherited { get; set; }
        public string InheritedRole { get; set; }
        public string SyncStatus { get; set; }
        public string LastError { get; set; }
        public DateTime? LastSyncedUtc { get; set; }
    }

    public sealed class ExternalDrivePermissionDto
    {
        public string PermissionId { get; set; }
        public string Type { get; set; }
        public string EmailAddress { get; set; }
        public string DisplayName { get; set; }
        public string Role { get; set; }
        public string RoleLabel { get; set; }
        public bool Inherited { get; set; }
        public string InheritedFrom { get; set; }
        public bool IsServiceAccount { get; set; }
        public bool IsLocked { get; set; }
    }

    public sealed class FolderAccessDetailDto
    {
        public string FolderId { get; set; }
        public string FolderName { get; set; }
        public string WebViewLink { get; set; }
        public string PresetKey { get; set; }
        public bool IsSystemTemp { get; set; }
        public bool DriveAutoSync { get; set; }
        public List<FolderPermissionUserDto> AssignedUsers { get; set; } = new();
        public List<ExternalDrivePermissionDto> ExternalPermissions { get; set; } = new();
    }

    public sealed class FolderUserAccessItemRequest
    {
        public Guid UserId { get; set; }
        public string Role { get; set; } = "reader";
    }

    public sealed class SaveFolderAccessRequest
    {
        public bool SendNotificationEmail { get; set; } = false;
        public List<FolderUserAccessItemRequest> Users { get; set; } = new();
    }

    public sealed class DriveAccessActionItemDto
    {
        public Guid? UserId { get; set; }
        public string UserName { get; set; }
        public string GoogleEmail { get; set; }
        public string FolderId { get; set; }
        public string FolderName { get; set; }
        public string Role { get; set; }
        public string Action { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }
    }

    public sealed class DriveAccessBatchResultDto
    {
        public bool Success { get; set; }
        public string FolderId { get; set; }
        public string FolderName { get; set; }
        public int GrantedCount { get; set; }
        public int UpdatedCount { get; set; }
        public int RevokedCount { get; set; }
        public int UnchangedCount { get; set; }
        public int FailedCount { get; set; }
        public List<DriveAccessActionItemDto> Items { get; set; } = new();
    }

    public sealed class DriveUserEmailChangeResultDto
    {
        public bool Success { get; set; }
        public Guid UserId { get; set; }
        public string OldGoogleEmail { get; set; }
        public string NewGoogleEmail { get; set; }
        public bool Changed { get; set; }
        public int MigratedCount { get; set; }
        public int RevokedCount { get; set; }
        public int FailedCount { get; set; }
        public List<DriveAccessActionItemDto> Items { get; set; } = new();
    }

    public sealed class DriveUserStatusChangeResultDto
    {
        public bool Success { get; set; }
        public Guid UserId { get; set; }
        public bool IsActive { get; set; }
        public int RevokedCount { get; set; }
        public int FailedCount { get; set; }
        public List<DriveAccessActionItemDto> Items { get; set; } = new();
    }

    public sealed class DriveSyncAllResultDto
    {
        public bool Success { get; set; }
        public int CheckedCount { get; set; }
        public int SyncedCount { get; set; }
        public int MissingCount { get; set; }
        public int ErrorCount { get; set; }
        public List<DriveAccessActionItemDto> Items { get; set; } = new();
    }
}