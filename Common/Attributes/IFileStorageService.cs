using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FarosAPI.WebApi.Common.Services
{
    public interface IFileStorageService
    {
        Task<DriveConnectionTestResult> TestConnectionAsync(
            Guid tenantId, string rootFolderId, CancellationToken ct = default);

        Task<DriveItemResult> EnsureFolderAsync(
            Guid tenantId, string rootFolderId, string parentFolderId,
            string folderName, string presetKey = null,
            IDictionary<string, string> appProperties = null,
            CancellationToken ct = default);

        Task<IReadOnlyList<DriveItemResult>> SyncRootPresetsAsync(
            Guid tenantId, string rootFolderId, string presetsFilePath,
            CancellationToken ct = default);

        Task<DriveItemResult> UploadFileAsync(
            Guid tenantId, string parentFolderId, Stream content,
            string fileName, string contentType,
            IDictionary<string, string> appProperties = null,
            CancellationToken ct = default);

        Task<DrivePermissionResult> GrantPermissionAsync(
            Guid tenantId, string fileOrFolderId, string googleEmail,
            string role = "reader", bool sendNotificationEmail = false,
            CancellationToken ct = default);

        Task RevokePermissionAsync(
            Guid tenantId, string fileOrFolderId, string permissionId,
            CancellationToken ct = default);

        Task TrashItemAsync(
            Guid tenantId, string fileOrFolderId, CancellationToken ct = default);
    }

    public sealed class DriveConnectionTestResult
    {
        public bool Success { get; set; }
        public string RootFolderId { get; set; }
        public string RootName { get; set; }
        public string DriveId { get; set; }
        public bool IsSharedDriveRoot { get; set; }
        public string ServiceAccountEmail { get; set; }
        public bool? CanAddChildren { get; set; }
        public bool? CanShare { get; set; }
        public bool? CanManageMembers { get; set; }
        public bool? CanTrashChildren { get; set; }
        public List<DriveItemResult> TopLevelFolders { get; set; } = new();
    }

    public sealed class DriveItemResult
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string MimeType { get; set; }
        public string WebViewLink { get; set; }
        public long? Size { get; set; }
        public bool CreatedNew { get; set; }
        public IDictionary<string, string> AppProperties { get; set; }
    }

    public sealed class DrivePermissionResult
    {
        public string PermissionId { get; set; }
        public string EmailAddress { get; set; }
        public string Role { get; set; }
        public string Type { get; set; }
    }
}