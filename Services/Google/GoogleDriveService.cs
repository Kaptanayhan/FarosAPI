// Path: FarosAPI.WebApi/Services/Google/GoogleDriveService.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.MultiTenancy;
using FarosAPI.WebApi.HostAdmin.Host;
using FarosAPI.WebApi.HostAdmin.Services;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Docs.v1;
using Google.Apis.Docs.v1.Data;
using Google.Apis.Download;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Upload;
using Microsoft.Extensions.Logging;
using DocsRequest = Google.Apis.Docs.v1.Data.Request;
using DriveFile = Google.Apis.Drive.v3.Data.File;
using DrivePermission = Google.Apis.Drive.v3.Data.Permission;

namespace FarosAPI.WebApi.Services.Google
{
    public class GoogleDriveFile
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string ParentId { get; set; }
        public string ParentName { get; set; }
        public string MimeType { get; set; }
        public long? Size { get; set; }
        public string WebViewLink { get; set; }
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
        public List<GoogleDriveItemResult> TopLevelFolders { get; set; } = new();
    }

    public sealed class GoogleDriveItemResult
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string MimeType { get; set; }
        public string WebViewLink { get; set; }
        public long? Size { get; set; }
        public bool CreatedNew { get; set; }
        public IDictionary<string, string> AppProperties { get; set; }
    }

    public sealed class DrivePermissionDetailItem
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public string Role { get; set; }
        public string EmailAddress { get; set; }
        public string DisplayName { get; set; }
        public bool Deleted { get; set; }
        public bool Inherited { get; set; }
        public string InheritedFrom { get; set; }
        public string InheritedRole { get; set; }
    }

    public sealed class DrivePresetFolderDto
    {
        public string Key { get; set; }
        public string Name { get; set; }
    }

    public sealed class DriveBusinessTypeOptionDto
    {
        public string Code { get; set; }
        public string Label { get; set; }
        public int FolderCount { get; set; }
        public int TotalFolderCount { get; set; }
        public List<DrivePresetFolderDto> Folders { get; set; } = new();
    }

    public sealed class DriveRootPresetsCatalog
    {
        public int Version { get; set; } = 1;
        public List<DrivePresetFolderDto> CommonFolders { get; set; } = new();
        public List<DriveBusinessTypeOptionDto> BusinessTypes { get; set; } = new();
    }

    public sealed class DriveSyncPresetsResult
    {
        public string BusinessTypeCode { get; set; }
        public string BusinessTypeLabel { get; set; }
        public bool UsedFallback { get; set; }
        public int CreatedCount { get; set; }
        public int ExistingCount { get; set; }
        public int TotalCount { get; set; }
        public List<GoogleDriveItemResult> Folders { get; set; } = new();
    }

    public sealed class DriveWriteTestResult
    {
        public bool Success { get; set; }
        public string RootFolderId { get; set; }
        public string RootName { get; set; }
        public string DriveId { get; set; }
        public string ServiceAccountEmail { get; set; }
        public string TestFolderId { get; set; }
        public string TestFolderName { get; set; }
        public string TestFolderUrl { get; set; }
        public string TestFileId { get; set; }
        public string TestFileName { get; set; }
        public string TestFileUrl { get; set; }
        public bool ContentVerified { get; set; }
        public bool KeepArtifacts { get; set; }
        public bool CleanedUp { get; set; }
        public string CleanupMode { get; set; }
        public long DurationMs { get; set; }
        public List<string> Steps { get; set; } = new();
        public string Message { get; set; }
    }

    public sealed class DriveCleanupItemResult
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Action { get; set; }
    }

    public sealed class DriveTestCleanupResult
    {
        public bool Success { get; set; }
        public int FoundCount { get; set; }
        public int DeletedCount { get; set; }
        public int TrashedCount { get; set; }
        public List<DriveCleanupItemResult> Items { get; set; } = new();
    }

    public class GoogleDriveService : IDisposable
    {
        private const string FolderMimeType = "application/vnd.google-apps.folder";
        private const string TestArtifactPropertyKey = "farosTestArtifact";
        private const string GeneralBusinessTypeCode = "General";

        public static readonly HashSet<string> AllowedFolderShareRoles = new(StringComparer.Ordinal)
        {
            "reader", "commenter", "writer"
        };

        private static readonly HashSet<string> AllowedDriveRoles = new(StringComparer.Ordinal)
        {
            "reader", "commenter", "writer", "fileOrganizer", "organizer"
        };

        private DriveService _service;
        private DocsService _docsService;
        private readonly ITenantProvider _contextService;
        private readonly IGoogleCredentialProvider _credentialProvider;
        private readonly ILogger<GoogleDriveService> _logger;

        private string _rootFolderId;
        private string _serviceAccountEmail;
        private string _driveId;
        private bool _driveIdResolved;

        public string RootFolderId => _rootFolderId;
        public string ServiceAccountEmail => _serviceAccountEmail;

        public GoogleDriveService(
            ITenantProvider contextService,
            IGoogleCredentialProvider credentialProvider,
            ILogger<GoogleDriveService> logger)
        {
            _contextService = contextService;
            _credentialProvider = credentialProvider;
            _logger = logger;
        }

        private void EnsureInitialized()
        {
            if (_service != null && _docsService != null) return;

            var tenant = _contextService.TenantObject as CustomTenant;
            if (tenant == null || string.IsNullOrWhiteSpace(tenant.DriveRootFolderId))
                throw new UserFriendlyException("Google Drive kök klasör ayarları eksik. Lütfen sistem yöneticisine danışın.");

            Initialize(tenant);
        }

        public void InitializeFromContext(ITenantProvider context)
        {
            if (context?.TenantObject is CustomTenant tenant)
            {
                Initialize(tenant);
            }
        }

        // JSON anahtarı tek kaynak olan HostGoogleCredential -> IGoogleCredentialProvider üzerinden okunur.
        public void Initialize(CustomTenant tenant)
        {
            if (tenant == null)
                throw new ArgumentNullException(nameof(tenant));

            if (string.IsNullOrWhiteSpace(tenant.DriveRootFolderId))
                throw new UserFriendlyException("Tenant Google Drive kök klasör ID değeri tanımlı değil.");

            DisposeClients();

            try
            {
                _rootFolderId = tenant.DriveRootFolderId.Trim();
                string json = _credentialProvider.GetServiceAccountJson(tenant.Oid);

                // JSON'u loglama! Yalnızca kimlik ve client_email okunur.
                var saCredential = CredentialFactory.FromJson<ServiceAccountCredential>(json);
                _serviceAccountEmail = saCredential.Id;

                var credential = saCredential.ToGoogleCredential()
                    .CreateScoped(
                        DriveService.Scope.Drive,
                        DocsService.Scope.Documents
                    );

                var initializer = new BaseClientService.Initializer
                {
                    HttpClientInitializer = credential,
                    ApplicationName = "Faros-Drive-App"
                };

                _service = new DriveService(initializer);
                _docsService = new DocsService(initializer);
            }
            catch (Exception ex)
            {
                DisposeClients();
                _logger.LogError(ex, "Google servisleri başlatılamadı. TenantId: {TenantId}", tenant.Oid);
                throw new InvalidOperationException($"Google servisleri başlatılamadı: {ex.Message}", ex);
            }
        }

        private void DisposeClients()
        {
            _service?.Dispose();
            _docsService?.Dispose();
            _service = null;
            _docsService = null;
            _rootFolderId = null;
            _serviceAccountEmail = null;
            _driveId = null;
            _driveIdResolved = false;
        }

        public void Dispose()
        {
            DisposeClients();
            GC.SuppressFinalize(this);
        }

        public static string FormatGoogleApiError(GoogleApiException ex)
        {
            if (ex == null) return "Bilinmeyen Google Drive hatası.";

            var raw = ex.Error?.Message ?? ex.Message ?? string.Empty;

            if (raw.Contains("Google Account", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains("associated with this email", StringComparison.OrdinalIgnoreCase))
            {
                return "Bu e-posta adresi bir Google hesabına bağlı değil. Geçerli bir Gmail / Google Workspace adresi girin.";
            }

            if (raw.Contains("inherited", StringComparison.OrdinalIgnoreCase))
            {
                return "Kalıtsal (Ortak Drive'dan gelen) izin bu klasörden değiştirilemez veya kaldırılamaz.";
            }

            if (ex.HttpStatusCode == HttpStatusCode.NotFound)
                return "Google Drive klasörü veya izni bulunamadı (404).";

            if ((int)ex.HttpStatusCode == 429)
                return "Google Drive istek limiti geçici olarak aşıldı. Kısa süre sonra tekrar deneyin.";

            if (ex.HttpStatusCode == HttpStatusCode.Forbidden)
                return string.IsNullOrWhiteSpace(raw)
                    ? "Google Drive yetki hatası (403)."
                    : $"Google Drive yetki hatası (403): {raw}";

            return string.IsNullOrWhiteSpace(raw)
                ? $"Google Drive API hatası ({(int)ex.HttpStatusCode})."
                : raw;
        }

        private static string EscapeDriveQueryValue(string value)
            => (value ?? string.Empty).Replace("\\", "\\\\").Replace("'", "\\'");

        private async Task<string> ResolveDriveIdAsync(CancellationToken ct = default)
        {
            if (_driveIdResolved) return _driveId;

            var req = _service.Files.Get(_rootFolderId);
            req.SupportsAllDrives = true;
            req.Fields = "id, driveId";
            var meta = await req.ExecuteAsync(ct);

            _driveId = meta.DriveId;
            _driveIdResolved = true;
            return _driveId;
        }

        private void ApplySharedDriveScope(FilesResource.ListRequest req, string driveId)
        {
            req.SupportsAllDrives = true;
            req.IncludeItemsFromAllDrives = true;
            if (!string.IsNullOrWhiteSpace(driveId))
            {
                req.Corpora = "drive";
                req.DriveId = driveId;
            }
        }

        // 1. METİN ALANLARINI BİRLEŞTİR
        public async Task MergeTextFieldsAsync(string fileId, Dictionary<string, string> values, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId) || values == null || values.Count == 0) return;

            var requests = values.Select(item => new DocsRequest
            {
                ReplaceAllText = new ReplaceAllTextRequest
                {
                    ContainsText = new SubstringMatchCriteria
                    {
                        Text = item.Key,
                        MatchCase = false
                    },
                    ReplaceText = item.Value ?? string.Empty
                }
            }).ToList();

            var batchUpdate = new BatchUpdateDocumentRequest { Requests = requests };
            await _docsService.Documents.BatchUpdate(batchUpdate, fileId).ExecuteAsync(ct);
        }

        // 2. RESİMLERİ BİRLEŞTİR (TEMP dosyayı işlem bitince otomatik siler)
        public async Task MergeImageFieldsAsync(
            string fileId,
            string placeholder,
            byte[] imageBytes,
            string parentFolderId = null,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId) || string.IsNullOrWhiteSpace(placeholder) || imageBytes == null || imageBytes.Length == 0)
                return;

            string objectId = await FindInlineObjectByAltTitleAsync(fileId, placeholder, ct);
            if (string.IsNullOrEmpty(objectId))
                throw new InvalidOperationException($"Doküman içinde '{placeholder}' isimli resim alanı (Alt Text) bulunamadı.");

            var (tempFileId, imageUrl) = await UploadTempImageForDocsAsync(imageBytes, null, $"{placeholder}.png", ct);

            try
            {
                var requests = new List<DocsRequest>
                {
                    new DocsRequest
                    {
                        ReplaceImage = new ReplaceImageRequest
                        {
                            ImageObjectId = objectId,
                            Uri = imageUrl,
                            ImageReplaceMethod = "CENTER_CROP"
                        }
                    }
                };

                await _docsService.Documents
                    .BatchUpdate(new BatchUpdateDocumentRequest { Requests = requests }, fileId)
                    .ExecuteAsync(ct);
            }
            catch (GoogleApiException ex)
            {
                _logger.LogError(ex, "Docs resim değiştirme hatası ({Status}). FileId: {FileId}, Placeholder: {Placeholder}",
                    ex.HttpStatusCode, fileId, placeholder);
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Docs resim değiştirme hatası. FileId: {FileId}, Placeholder: {Placeholder}", fileId, placeholder);
                throw new InvalidOperationException($"Docs resim güncelleme hatası: {ex.Message}", ex);
            }
            finally
            {
                await TryDeleteFileAsync(tempFileId);
            }
        }

        // 3. DOSYA KOPYALA
        public async Task<string> CopyFileAsync(string fileId, string newName, string targetFolderId, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId)) throw new ArgumentException("Kaynak dosya ID boş olamaz.", nameof(fileId));
            if (string.IsNullOrWhiteSpace(targetFolderId)) throw new ArgumentException("Hedef klasör ID boş olamaz.", nameof(targetFolderId));

            var driveFile = new DriveFile
            {
                Name = newName,
                Parents = new List<string> { targetFolderId.Trim() }
            };

            var request = _service.Files.Copy(driveFile, fileId.Trim());
            request.SupportsAllDrives = true;
            request.Fields = "id";

            var result = await request.ExecuteAsync(ct);
            return result.Id;
        }

        // 4. KLASÖR OLUŞTUR / BUL
        public async Task<string> GetOrCreateFolderAsync(string folderName, string parentFolderId = null, CancellationToken ct = default)
        {
            var result = await EnsurePresetFolderAsync(folderName, parentFolderId, ct: ct);
            return result.Id;
        }

        // 5. PRESET / appProperties DESTEKLİ KLASÖR BUL VEYA OLUŞTUR (Çift klasör açmaz)
        public async Task<GoogleDriveItemResult> EnsurePresetFolderAsync(
            string folderName,
            string parentFolderId = null,
            string presetKey = null,
            IDictionary<string, string> appProperties = null,
            CancellationToken ct = default)
        {
            EnsureInitialized();

            if (string.IsNullOrWhiteSpace(folderName))
                throw new ArgumentException("Klasör adı boş olamaz.", nameof(folderName));

            string cleanName = folderName.Trim();
            string actualParentId = string.IsNullOrWhiteSpace(parentFolderId) ? _rootFolderId : parentFolderId.Trim();

            if (string.IsNullOrWhiteSpace(actualParentId) || actualParentId == ".")
                throw new InvalidOperationException("Klasör oluşturulacak Parent ID bulunamadı.");

            try
            {
                string driveId = await ResolveDriveIdAsync(ct);

                if (!string.IsNullOrWhiteSpace(presetKey))
                {
                    var byKey = await FindFolderCoreAsync(
                        driveId, actualParentId,
                        $"appProperties has {{ key='farosPresetKey' and value='{EscapeDriveQueryValue(presetKey.Trim())}' }}",
                        ct);
                    if (byKey != null)
                        return await PatchMissingPropertiesAndMapAsync(byKey, null, appProperties, createdNew: false, ct);
                }

                var byName = await FindFolderCoreAsync(
                    driveId, actualParentId,
                    $"name = '{EscapeDriveQueryValue(cleanName)}'",
                    ct);

                if (byName != null)
                    return await PatchMissingPropertiesAndMapAsync(byName, presetKey, appProperties, createdNew: false, ct);

                var props = new Dictionary<string, string>();
                if (!string.IsNullOrWhiteSpace(presetKey)) props["farosPresetKey"] = presetKey.Trim();
                if (appProperties != null)
                {
                    foreach (var kv in appProperties)
                    {
                        if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value != null)
                            props[kv.Key] = kv.Value;
                    }
                }

                var newFolder = new DriveFile
                {
                    Name = cleanName,
                    MimeType = FolderMimeType,
                    Parents = new List<string> { actualParentId },
                    AppProperties = props.Count > 0 ? props : null
                };

                var createRequest = _service.Files.Create(newFolder);
                createRequest.SupportsAllDrives = true;
                createRequest.Fields = "id, name, mimeType, webViewLink, appProperties";

                var created = await createRequest.ExecuteAsync(ct);
                return MapDriveItem(created, createdNew: true);
            }
            catch (GoogleApiException ex)
            {
                _logger.LogError(ex, "Drive klasör API hatası ({Status}). Name: {FolderName}, ParentId: {ParentId}",
                    ex.HttpStatusCode, cleanName, actualParentId);
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Drive klasör hatası. Name: {FolderName}, ParentId: {ParentId}", cleanName, actualParentId);
                throw new InvalidOperationException($"Drive klasör hatası ('{cleanName}'): {ex.Message}", ex);
            }
        }

        private async Task<GoogleDriveItemResult> PatchMissingPropertiesAndMapAsync(
            DriveFile existing,
            string presetKey,
            IDictionary<string, string> appProperties,
            bool createdNew,
            CancellationToken ct)
        {
            var patchProps = new Dictionary<string, string>();
            bool hasKey(string key) => existing.AppProperties != null && existing.AppProperties.ContainsKey(key);

            if (!string.IsNullOrWhiteSpace(presetKey) && !hasKey("farosPresetKey"))
                patchProps["farosPresetKey"] = presetKey.Trim();

            if (appProperties != null)
            {
                foreach (var kv in appProperties)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value != null && !hasKey(kv.Key))
                        patchProps[kv.Key] = kv.Value;
                }
            }

            if (patchProps.Count > 0)
            {
                var patch = new DriveFile { AppProperties = patchProps };
                var updateReq = _service.Files.Update(patch, existing.Id);
                updateReq.SupportsAllDrives = true;
                updateReq.Fields = "id, name, mimeType, webViewLink, appProperties";
                existing = await updateReq.ExecuteAsync(ct);
            }

            return MapDriveItem(existing, createdNew);
        }

        private async Task<DriveFile> FindFolderCoreAsync(
            string driveId, string parentFolderId, string extraClause, CancellationToken ct)
        {
            var req = _service.Files.List();
            ApplySharedDriveScope(req, driveId);
            req.PageSize = 5;
            req.Q = $"'{EscapeDriveQueryValue(parentFolderId)}' in parents and mimeType = '{FolderMimeType}' and trashed = false and {extraClause}";
            req.Fields = "files(id, name, mimeType, webViewLink, appProperties)";
            var res = await req.ExecuteAsync(ct);
            return res.Files?.FirstOrDefault();
        }

        // 5B. AKTİF TENANT KÖKÜNÜN DOĞRUDAN ANA KLASÖRLERİNİ LİSTELE
        public async Task<List<GoogleDriveItemResult>> GetTopLevelFoldersAsync(CancellationToken ct = default)
        {
            EnsureInitialized();
            string driveId = await ResolveDriveIdAsync(ct);

            var topLevelFolders = new List<GoogleDriveItemResult>();
            string pageToken = null;
            do
            {
                var listReq = _service.Files.List();
                ApplySharedDriveScope(listReq, driveId);
                listReq.PageSize = 100;
                listReq.PageToken = pageToken;
                listReq.Q = $"'{EscapeDriveQueryValue(_rootFolderId)}' in parents and mimeType = '{FolderMimeType}' and trashed = false";
                listReq.Fields = "nextPageToken, files(id, name, mimeType, webViewLink, appProperties)";
                var folders = await listReq.ExecuteAsync(ct);

                if (folders.Files != null)
                    topLevelFolders.AddRange(folders.Files.Select(f => MapDriveItem(f, createdNew: false)));

                pageToken = folders.NextPageToken;
            }
            while (!string.IsNullOrEmpty(pageToken));

            return topLevelFolders
                .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // 5C. TENANT İZOLASYON KİLİDİ — folderId aktif tenant kökünün doğrudan alt klasörü mü?
        public async Task<GoogleDriveItemResult> EnsureDirectChildFolderOfRootAsync(
            string folderId,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId))
                throw new ArgumentException("Klasör ID boş olamaz.", nameof(folderId));

            string driveId = await ResolveDriveIdAsync(ct);

            var getReq = _service.Files.Get(folderId.Trim());
            getReq.SupportsAllDrives = true;
            getReq.Fields = "id, name, mimeType, driveId, parents, trashed, webViewLink, appProperties";
            var meta = await getReq.ExecuteAsync(ct);

            if (meta.Trashed == true)
                throw new InvalidOperationException("Bu klasör çöp kutusunda.");

            if (!string.Equals(meta.MimeType, FolderMimeType, StringComparison.Ordinal))
                throw new InvalidOperationException("Belirtilen öğe bir klasör değil.");

            if (!string.IsNullOrWhiteSpace(driveId) &&
                !string.Equals(meta.DriveId, driveId, StringComparison.Ordinal))
            {
                throw new UnauthorizedAccessException("Bu klasör aktif firmanın Ortak Drive alanına ait değil.");
            }

            bool isDirectChild = meta.Parents != null &&
                meta.Parents.Any(p => string.Equals(p, _rootFolderId, StringComparison.Ordinal));

            if (!isDirectChild)
                throw new UnauthorizedAccessException("Yetki tanımları yalnızca kök dizindeki ana klasörlere yapılabilir.");

            return MapDriveItem(meta, createdNew: false);
        }

        // 6. KLASÖRDEKİ DOSYALARI LİSTELE (Pagination + Shared Drive Corpora destekli)
        public async Task<List<GoogleDriveFile>> GetFilesAsync(string folderId, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId)) return new List<GoogleDriveFile>();

            var files = new List<GoogleDriveFile>();
            string escapedFolderId = EscapeDriveQueryValue(folderId.Trim());
            string pageToken = null;

            try
            {
                string driveId = await ResolveDriveIdAsync(ct);

                do
                {
                    var request = _service.Files.List();
                    ApplySharedDriveScope(request, driveId);
                    request.Q = $"'{escapedFolderId}' in parents and trashed = false";
                    request.Fields = "nextPageToken, files(id, name, size, mimeType, webViewLink)";
                    request.PageSize = 100;
                    request.PageToken = pageToken;

                    var response = await request.ExecuteAsync(ct);
                    if (response.Files != null)
                    {
                        files.AddRange(response.Files.Select(f => new GoogleDriveFile
                        {
                            Id = f.Id,
                            Name = f.Name,
                            ParentId = folderId,
                            MimeType = f.MimeType,
                            Size = f.Size,
                            WebViewLink = f.WebViewLink
                        }));
                    }

                    pageToken = response.NextPageToken;
                }
                while (!string.IsNullOrEmpty(pageToken));

                return files;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Drive dosya listeleme hatası. FolderId: {FolderId}", folderId);
                throw;
            }
        }

        // 7. ŞABLONLARI ALT KLASÖRLERLE BİRLİKTE TARA
        public Task<List<GoogleDriveFile>> GetAllGoogleTemplatesRecursiveAsync(
            string folderId, string currentFolderName = null, CancellationToken ct = default)
            => GetAllGoogleTemplatesRecursiveCoreAsync(folderId, currentFolderName, new HashSet<string>(StringComparer.Ordinal), ct);

        private async Task<List<GoogleDriveFile>> GetAllGoogleTemplatesRecursiveCoreAsync(
            string folderId, string currentFolderName, HashSet<string> visited, CancellationToken ct)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId)) return new List<GoogleDriveFile>();

            string cleanFolderId = folderId.Trim();
            if (!visited.Add(cleanFolderId)) return new List<GoogleDriveFile>();

            var allFiles = new List<GoogleDriveFile>();
            string escapedFolderId = EscapeDriveQueryValue(cleanFolderId);
            string folderLabel = string.IsNullOrWhiteSpace(currentFolderName) ? "TEMPLATES" : currentFolderName;

            try
            {
                string driveId = await ResolveDriveIdAsync(ct);

                string filePageToken = null;
                do
                {
                    var fileRequest = _service.Files.List();
                    ApplySharedDriveScope(fileRequest, driveId);
                    fileRequest.Q = $"'{escapedFolderId}' in parents and trashed = false and (" +
                                    "mimeType = 'application/vnd.google-apps.document' or " +
                                    "mimeType = 'application/vnd.google-apps.spreadsheet')";
                    fileRequest.Fields = "nextPageToken, files(id, name, mimeType, webViewLink)";
                    fileRequest.PageSize = 100;
                    fileRequest.PageToken = filePageToken;

                    var result = await fileRequest.ExecuteAsync(ct);
                    if (result.Files != null)
                    {
                        foreach (var f in result.Files)
                        {
                            allFiles.Add(new GoogleDriveFile
                            {
                                Id = f.Id,
                                Name = f.Name,
                                ParentId = cleanFolderId,
                                ParentName = folderLabel,
                                MimeType = f.MimeType,
                                WebViewLink = f.WebViewLink
                            });
                        }
                    }

                    filePageToken = result.NextPageToken;
                }
                while (!string.IsNullOrEmpty(filePageToken));

                string folderPageToken = null;
                do
                {
                    var folderRequest = _service.Files.List();
                    ApplySharedDriveScope(folderRequest, driveId);
                    folderRequest.Q = $"'{escapedFolderId}' in parents and mimeType = '{FolderMimeType}' and trashed = false";
                    folderRequest.Fields = "nextPageToken, files(id, name)";
                    folderRequest.PageSize = 100;
                    folderRequest.PageToken = folderPageToken;

                    var folders = await folderRequest.ExecuteAsync(ct);
                    if (folders.Files != null)
                    {
                        foreach (var subFolder in folders.Files)
                        {
                            var subFiles = await GetAllGoogleTemplatesRecursiveCoreAsync(subFolder.Id, subFolder.Name, visited, ct);
                            allFiles.AddRange(subFiles);
                        }
                    }

                    folderPageToken = folders.NextPageToken;
                }
                while (!string.IsNullOrEmpty(folderPageToken));

                return allFiles;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Google şablon tarama hatası. FolderId: {FolderId}", cleanFolderId);
                throw;
            }
        }

        // 8. METİN PLACEHOLDER TARAMA
        public async Task<List<string>> GetDocumentPlaceholdersAsync(string fileId, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId)) return new List<string>();

            try
            {
                var request = _service.Files.Export(fileId.Trim(), "text/plain");
                using var stream = new MemoryStream();
                await request.DownloadAsync(stream, ct);
                stream.Position = 0;

                using var reader = new StreamReader(stream);
                string content = await reader.ReadToEndAsync(ct);

                var regex = new Regex(@"(\{\{.*?\}\}|\[\[.*?\]\])");
                return regex.Matches(content)
                            .Cast<Match>()
                            .Select(m => m.Value.Trim())
                            .Distinct()
                            .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Placeholder tarama hatası. FileId: {FileId}", fileId);
                throw;
            }
        }

        // 9. GÖRSEL PLACEHOLDER BULMA & LİSTELEME
        public async Task<string> FindInlineObjectByAltTitleAsync(string documentId, string altTitle, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(documentId) || string.IsNullOrWhiteSpace(altTitle)) return null;

            var doc = await _docsService.Documents.Get(documentId.Trim()).ExecuteAsync(ct);
            if (doc.InlineObjects == null) return null;

            foreach (var obj in doc.InlineObjects)
            {
                var embeddedObject = obj.Value.InlineObjectProperties?.EmbeddedObject;
                if (embeddedObject == null) continue;

                string title = embeddedObject.Title?.Trim() ?? string.Empty;
                string description = embeddedObject.Description?.Trim() ?? string.Empty;

                if (title.Equals(altTitle, StringComparison.OrdinalIgnoreCase) ||
                    description.Equals(altTitle, StringComparison.OrdinalIgnoreCase))
                {
                    return obj.Key;
                }
            }

            return null;
        }

        public async Task<List<string>> GetImageAltTitlesAsync(string fileId, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId)) return new List<string>();

            var titles = new List<string>();
            try
            {
                var doc = await _docsService.Documents.Get(fileId.Trim()).ExecuteAsync(ct);
                if (doc.InlineObjects != null)
                {
                    foreach (var entry in doc.InlineObjects)
                    {
                        var embedded = entry.Value.InlineObjectProperties?.EmbeddedObject;
                        if (embedded == null) continue;

                        var title = embedded.Title?.Trim();
                        if (!string.IsNullOrEmpty(title)) titles.Add(title);

                        var desc = embedded.Description?.Trim();
                        if (!string.IsNullOrEmpty(desc)) titles.Add(desc);
                    }
                }

                return titles.Distinct().ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Görsel Alt Text listeleme hatası. FileId: {FileId}", fileId);
                throw;
            }
        }

        // 10. GEÇİCİ RESİM YÜKLEME VE SİLME
        public async Task<(string FileId, string DownloadUrl)> UploadTempImageForDocsAsync(
            byte[] imageBytes,
            string parentFolderId = null,
            string fileName = "TEMP_IMAGE.png",
            CancellationToken ct = default)
        {
            EnsureInitialized();
            if (imageBytes == null || imageBytes.Length == 0)
                throw new ArgumentException("Görsel içeriği boş olamaz.", nameof(imageBytes));

            string baseFolderId = string.IsNullOrWhiteSpace(parentFolderId) ? _rootFolderId : parentFolderId.Trim();
            string tempFolderId = await GetOrCreateFolderAsync("TEMP", baseFolderId, ct);

            var fileMetadata = new DriveFile
            {
                Name = $"{Guid.NewGuid()}_{fileName}",
                MimeType = "image/png",
                Parents = new List<string> { tempFolderId }
            };

            string uploadedFileId = null;
            try
            {
                using var stream = new MemoryStream(imageBytes);
                var uploadRequest = _service.Files.Create(fileMetadata, stream, "image/png");
                uploadRequest.SupportsAllDrives = true;
                uploadRequest.Fields = "id";

                var progress = await uploadRequest.UploadAsync(ct);
                if (progress.Status != UploadStatus.Completed)
                {
                    if (progress.Exception != null) throw progress.Exception;
                    throw new InvalidOperationException($"Geçici görsel yükleme tamamlanamadı ({progress.Status}).");
                }

                uploadedFileId = uploadRequest.ResponseBody?.Id;
                if (string.IsNullOrEmpty(uploadedFileId))
                    throw new InvalidOperationException("Geçici görsel yüklendi ancak Google Drive dosya ID döndürmedi.");

                var permission = new DrivePermission
                {
                    Type = "anyone",
                    Role = "reader"
                };

                var permReq = _service.Permissions.Create(permission, uploadedFileId);
                permReq.SupportsAllDrives = true;
                permReq.Fields = "id";
                await permReq.ExecuteAsync(ct);

                return (uploadedFileId, $"https://drive.google.com/uc?export=download&id={uploadedFileId}");
            }
            catch (GoogleApiException ex)
            {
                if (!string.IsNullOrEmpty(uploadedFileId))
                    await TryDeleteFileAsync(uploadedFileId);

                _logger.LogError(ex, "Geçici görsel yükleme API hatası ({Status}). ParentId: {ParentId}",
                    ex.HttpStatusCode, baseFolderId);
                throw;
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(uploadedFileId))
                    await TryDeleteFileAsync(uploadedFileId);

                _logger.LogError(ex, "Geçici görsel yükleme hatası. ParentId: {ParentId}", baseFolderId);
                throw new InvalidOperationException($"Drive geçici görsel yükleme hatası: {ex.Message}", ex);
            }
        }

        public async Task DeleteFileAsync(string fileId, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId)) return;

            var deleteRequest = _service.Files.Delete(fileId.Trim());
            deleteRequest.SupportsAllDrives = true;
            await deleteRequest.ExecuteAsync(ct);
        }

        public async Task TrashItemAsync(string fileOrFolderId, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileOrFolderId)) return;

            var req = _service.Files.Update(new DriveFile { Trashed = true }, fileOrFolderId.Trim());
            req.SupportsAllDrives = true;
            await req.ExecuteAsync(ct);
        }

        private async Task<string> DeleteOrTrashWithFallbackAsync(string itemId, CancellationToken ct)
        {
            try
            {
                await DeleteFileAsync(itemId, ct);
                return "deleted";
            }
            catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
            {
                return "already_missing";
            }
            catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.Forbidden)
            {
                await TrashItemAsync(itemId, ct);
                return "trashed";
            }
        }

        private async Task TryDeleteFileAsync(string fileId)
        {
            if (string.IsNullOrWhiteSpace(fileId)) return;

            try
            {
                await DeleteFileAsync(fileId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Geçici Drive dosyası silinemedi. FileId: {FileId}", fileId);
            }
        }

        // 11. GENEL DOSYA YÜKLEME
        public async Task<GoogleDriveItemResult> UploadFileAsync(
            string parentFolderId,
            Stream content,
            string fileName,
            string contentType,
            IDictionary<string, string> appProperties = null,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentException("Dosya adı boş olamaz.", nameof(fileName));

            string targetParent = string.IsNullOrWhiteSpace(parentFolderId) ? _rootFolderId : parentFolderId.Trim();

            var meta = new DriveFile
            {
                Name = fileName.Trim(),
                Parents = new List<string> { targetParent },
                AppProperties = appProperties != null && appProperties.Count > 0
                    ? new Dictionary<string, string>(appProperties)
                    : null
            };

            var req = _service.Files.Create(
                meta,
                content,
                string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
            req.SupportsAllDrives = true;
            req.Fields = "id, name, mimeType, size, webViewLink, appProperties";

            var progress = await req.UploadAsync(ct);
            if (progress.Status != UploadStatus.Completed)
            {
                if (progress.Exception is GoogleApiException gex) throw gex;
                throw new InvalidOperationException(
                    $"Drive yükleme başarısız ({progress.Status}): {progress.Exception?.Message}",
                    progress.Exception);
            }

            if (req.ResponseBody == null)
                throw new InvalidOperationException("Dosya yüklendi ancak Drive yanıt gövdesi boş döndü.");

            return MapDriveItem(req.ResponseBody, createdNew: true);
        }


        // 11B. DOSYAYI BAŞKA KLASÖRE TAŞI (Archive vb. için)
        public async Task MoveFileAsync(
            string fileId,
            string newParentFolderId,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId))
                throw new ArgumentException("Dosya ID boş olamaz.", nameof(fileId));
            if (string.IsNullOrWhiteSpace(newParentFolderId))
                throw new ArgumentException("Hedef klasör ID boş olamaz.", nameof(newParentFolderId));

            string cleanFileId = fileId.Trim();
            string cleanNewParentId = newParentFolderId.Trim();

            var getRequest = _service.Files.Get(cleanFileId);
            getRequest.SupportsAllDrives = true;
            getRequest.Fields = "parents";
            var file = await getRequest.ExecuteAsync(ct);

            var previousParents = file.Parents != null && file.Parents.Count > 0
                ? string.Join(",", file.Parents)
                : string.Empty;

            var updateRequest = _service.Files.Update(new DriveFile(), cleanFileId);
            updateRequest.SupportsAllDrives = true;
            updateRequest.AddParents = cleanNewParentId;
            if (!string.IsNullOrEmpty(previousParents))
                updateRequest.RemoveParents = previousParents;
            updateRequest.Fields = "id, parents";

            await updateRequest.ExecuteAsync(ct);
        }


        // 11C. DOSYAYI BAĞLANTIYLA GÖRÜNTÜLENEBİLİR YAP (anyone/reader) VE THUMBNAIL URL DÖNDÜR
        public async Task<string> MakeFilePublicAndGetThumbnailUrlAsync(
            string fileId,
            int size = 400,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId))
                throw new ArgumentException("Dosya ID boş olamaz.", nameof(fileId));

            string cleanFileId = fileId.Trim();

            try
            {
                var permission = new DrivePermission
                {
                    Type = "anyone",
                    Role = "reader"
                };

                var permReq = _service.Permissions.Create(permission, cleanFileId);
                permReq.SupportsAllDrives = true;
                permReq.Fields = "id";
                await permReq.ExecuteAsync(ct);

                return $"https://drive.google.com/thumbnail?id={cleanFileId}&sz=w{size}";
            }
            catch (GoogleApiException ex)
            {
                _logger.LogError(ex, "Drive herkese açık okuma izni verme API hatası ({Status}). FileId: {FileId}",
                    ex.HttpStatusCode, cleanFileId);
                throw;
            }
        }
        // 12. YETKİ VER / GÜNCELLE / SİL / LİSTELE / KONTROL ET
        public async Task<string> GrantAccessByIdAsync(
            string folderId, string userEmail, string role = "reader", CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId)) throw new ArgumentException("Klasör ID boş olamaz.", nameof(folderId));
            if (string.IsNullOrWhiteSpace(userEmail)) throw new ArgumentException("Kullanıcı e-posta adresi boş olamaz.", nameof(userEmail));

            string normalizedRole = string.IsNullOrWhiteSpace(role) ? "reader" : role.Trim();
            if (!AllowedDriveRoles.Contains(normalizedRole))
                throw new ArgumentException($"Geçersiz Drive rolü: {normalizedRole}", nameof(role));

            try
            {
                var permission = new DrivePermission
                {
                    Role = normalizedRole,
                    Type = "user",
                    EmailAddress = userEmail.Trim()
                };

                var request = _service.Permissions.Create(permission, folderId.Trim());
                request.SendNotificationEmail = false;
                request.SupportsAllDrives = true;
                request.Fields = "id";

                var created = await request.ExecuteAsync(ct);
                return created.Id;
            }
            catch (GoogleApiException ex)
            {
                _logger.LogError(ex, "Drive yetki verme API hatası ({Status}). FolderId: {FolderId}, Email: {Email}, Role: {Role}",
                    ex.HttpStatusCode, folderId, userEmail, normalizedRole);
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Drive yetki verme hatası. FolderId: {FolderId}, Email: {Email}", folderId, userEmail);
                throw;
            }
        }

        // Klasör bazlı paylaşım (yalnızca reader | commenter | writer) + isteğe bağlı Google bildirim maili
        public async Task<string> GrantFolderShareWithOptionsAsync(
            string folderId,
            string userEmail,
            string role = "reader",
            bool sendNotificationEmail = false,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId)) throw new ArgumentException("Klasör ID boş olamaz.", nameof(folderId));
            if (string.IsNullOrWhiteSpace(userEmail)) throw new ArgumentException("Kullanıcı e-posta adresi boş olamaz.", nameof(userEmail));

            string normalizedRole = string.IsNullOrWhiteSpace(role) ? "reader" : role.Trim().ToLowerInvariant();
            if (!AllowedFolderShareRoles.Contains(normalizedRole))
                throw new ArgumentException($"Klasör paylaşımı için geçersiz rol: {normalizedRole} (reader, commenter, writer).", nameof(role));

            try
            {
                var permission = new DrivePermission
                {
                    Role = normalizedRole,
                    Type = "user",
                    EmailAddress = userEmail.Trim().ToLowerInvariant()
                };

                var request = _service.Permissions.Create(permission, folderId.Trim());
                request.SendNotificationEmail = sendNotificationEmail;
                request.SupportsAllDrives = true;
                request.Fields = "id";

                var created = await request.ExecuteAsync(ct);
                return created.Id;
            }
            catch (GoogleApiException ex)
            {
                _logger.LogError(ex, "Klasör paylaşım API hatası ({Status}). FolderId: {FolderId}, Email: {Email}, Role: {Role}",
                    ex.HttpStatusCode, folderId, userEmail, normalizedRole);
                throw;
            }
        }

        // Sil-ekle yapmadan rol güncelle (reader <-> commenter <-> writer)
        public async Task UpdateAccessRoleAsync(
            string folderId,
            string permissionId,
            string role,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId)) throw new ArgumentException("Klasör ID boş olamaz.", nameof(folderId));
            if (string.IsNullOrWhiteSpace(permissionId)) throw new ArgumentException("İzin ID boş olamaz.", nameof(permissionId));

            string normalizedRole = string.IsNullOrWhiteSpace(role) ? "reader" : role.Trim().ToLowerInvariant();
            if (!AllowedFolderShareRoles.Contains(normalizedRole))
                throw new ArgumentException($"Klasör paylaşımı için geçersiz rol: {normalizedRole} (reader, commenter, writer).", nameof(role));

            try
            {
                // Drive API v3 Permissions.Update gövdesinde yalnızca değiştirilebilir role alanı gönderilir.
                var updateBody = new DrivePermission { Role = normalizedRole };
                var request = _service.Permissions.Update(updateBody, folderId.Trim(), permissionId.Trim());
                request.SupportsAllDrives = true;
                request.Fields = "id, role";
                await request.ExecuteAsync(ct);
            }
            catch (GoogleApiException ex)
            {
                _logger.LogError(ex, "Drive rol güncelleme API hatası ({Status}). FolderId: {FolderId}, PermissionId: {PermissionId}, Role: {Role}",
                    ex.HttpStatusCode, folderId, permissionId, normalizedRole);
                throw;
            }
        }

        // Klasörün canlı izinlerini kalıtım bilgisiyle (permissionDetails) getir
        public async Task<List<DrivePermissionDetailItem>> ListPermissionsAsync(
            string folderId,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId)) return new List<DrivePermissionDetailItem>();

            var items = new List<DrivePermissionDetailItem>();
            string pageToken = null;

            do
            {
                var request = _service.Permissions.List(folderId.Trim());
                request.SupportsAllDrives = true;
                request.PageSize = 100;
                request.PageToken = pageToken;
                request.Fields = "nextPageToken, permissions(id, type, role, emailAddress, displayName, deleted, permissionDetails(inherited, inheritedFrom, role))";

                var response = await request.ExecuteAsync(ct);
                if (response.Permissions != null)
                {
                    foreach (var p in response.Permissions)
                    {
                        var inheritedDetail = p.PermissionDetails?.FirstOrDefault(d => d.Inherited == true);
                        items.Add(new DrivePermissionDetailItem
                        {
                            Id = p.Id,
                            Type = p.Type,
                            Role = p.Role,
                            EmailAddress = p.EmailAddress,
                            DisplayName = p.DisplayName,
                            Deleted = p.Deleted == true,
                            Inherited = inheritedDetail != null,
                            InheritedFrom = inheritedDetail?.InheritedFrom,
                            InheritedRole = inheritedDetail?.Role
                        });
                    }
                }

                pageToken = response.NextPageToken;
            }
            while (!string.IsNullOrEmpty(pageToken));

            return items;
        }

        public async Task<bool> RevokeAccessByIdAsync(string fileId, string permissionId, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId) || string.IsNullOrWhiteSpace(permissionId))
                return false;

            try
            {
                var request = _service.Permissions.Delete(fileId.Trim(), permissionId.Trim());
                request.SupportsAllDrives = true;
                await request.ExecuteAsync(ct);
                return true;
            }
            catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogInformation("Drive izni zaten bulunamadı (404), kaldırılmış kabul edildi. FileId: {FileId}, PermissionId: {PermissionId}",
                    fileId, permissionId);
                return true;
            }
            catch (GoogleApiException ex)
            {
                _logger.LogError(ex, "Drive erişim kaldırma API hatası ({Status}): {Message}. FileId: {FileId}, PermissionId: {PermissionId}",
                    ex.HttpStatusCode, ex.Error?.Message ?? ex.Message, fileId, permissionId);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Drive erişim kaldırma hatası. FileId: {FileId}, PermissionId: {PermissionId}", fileId, permissionId);
                return false;
            }
        }

        public async Task<string> GetPermissionIdByEmailAsync(string folderId, string userEmail, CancellationToken ct = default)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId) || string.IsNullOrWhiteSpace(userEmail))
                return null;

            string targetEmail = userEmail.Trim();
            string pageToken = null;

            try
            {
                do
                {
                    var request = _service.Permissions.List(folderId.Trim());
                    request.Fields = "nextPageToken, permissions(id, emailAddress)";
                    request.PageSize = 100;
                    request.PageToken = pageToken;
                    request.SupportsAllDrives = true;

                    var response = await request.ExecuteAsync(ct);
                    var match = response.Permissions?.FirstOrDefault(p =>
                        !string.IsNullOrEmpty(p.EmailAddress) &&
                        p.EmailAddress.Equals(targetEmail, StringComparison.OrdinalIgnoreCase));

                    if (match != null) return match.Id;

                    pageToken = response.NextPageToken;
                }
                while (!string.IsNullOrEmpty(pageToken));

                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Drive yetki sorgulama hatası. FolderId: {FolderId}, Email: {Email}", folderId, targetEmail);
                throw;
            }
        }

        public async Task<bool> CheckAccessByIdAsync(string folderId, string userEmail, CancellationToken ct = default)
        {
            try
            {
                return !string.IsNullOrEmpty(await GetPermissionIdByEmailAsync(folderId, userEmail, ct));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Drive yetki kontrolü başarısız. FolderId: {FolderId}, Email: {Email}", folderId, userEmail);
                return false;
            }
        }

        // 13. BAĞLANTIYI TEST ET
        public async Task<DriveConnectionTestResult> TestConnectionAsync(CancellationToken ct = default)
        {
            EnsureInitialized();

            var fileReq = _service.Files.Get(_rootFolderId);
            fileReq.SupportsAllDrives = true;
            fileReq.Fields = "id, name, mimeType, driveId, capabilities(canAddChildren, canShare, canEdit, canTrash)";
            var rootMeta = await fileReq.ExecuteAsync(ct);

            _driveId = rootMeta.DriveId;
            _driveIdResolved = true;

            var isSharedDriveRoot = !string.IsNullOrWhiteSpace(_driveId)
                && string.Equals(rootMeta.Id, _driveId, StringComparison.Ordinal);

            string rootName = rootMeta.Name;
            bool? canAddChildren = rootMeta.Capabilities?.CanAddChildren;
            bool? canShare = rootMeta.Capabilities?.CanShare;
            bool? canTrashChildren = rootMeta.Capabilities?.CanTrash;
            bool? canManageMembers = null;

            if (isSharedDriveRoot)
            {
                try
                {
                    var driveInfo = await _service.Drives.Get(_driveId).ExecuteAsync(ct);
                    if (!string.IsNullOrWhiteSpace(driveInfo.Name)) rootName = driveInfo.Name;
                    canManageMembers = driveInfo.Capabilities?.CanManageMembers;
                    canTrashChildren = driveInfo.Capabilities?.CanTrashChildren ?? canTrashChildren;
                    canAddChildren = driveInfo.Capabilities?.CanAddChildren ?? canAddChildren;
                    canShare = driveInfo.Capabilities?.CanShare ?? canShare;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Drives.Get okunamadı (kısıtlı rol olabilir). DriveId: {DriveId}", _driveId);
                }
            }

            var topLevelFolders = await GetTopLevelFoldersAsync(ct);

            return new DriveConnectionTestResult
            {
                Success = true,
                RootFolderId = _rootFolderId,
                RootName = rootName,
                DriveId = _driveId,
                IsSharedDriveRoot = isSharedDriveRoot,
                ServiceAccountEmail = _serviceAccountEmail,
                CanAddChildren = canAddChildren,
                CanShare = canShare,
                CanManageMembers = canManageMembers,
                CanTrashChildren = canTrashChildren,
                TopLevelFolders = topLevelFolders
            };
        }

        // 14. GERÇEK DOSYA SİSTEMİ TESTİ (Klasör aç -> test.txt yaz -> geri oku -> isteğe bağlı sil)
        public async Task<DriveWriteTestResult> RunWriteDeleteTestAsync(
            string tenantLabel = null,
            bool keepArtifacts = false,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            var sw = Stopwatch.StartNew();
            var steps = new List<string>();
            string testFolderId = null;
            string testFileId = null;

            try
            {
                var rootReq = _service.Files.Get(_rootFolderId);
                rootReq.SupportsAllDrives = true;
                rootReq.Fields = "id, name, driveId";
                var rootMeta = await rootReq.ExecuteAsync(ct);
                _driveId = rootMeta.DriveId;
                _driveIdResolved = true;

                string rootName = rootMeta.Name;
                if (!string.IsNullOrWhiteSpace(_driveId) &&
                    string.Equals(rootMeta.Id, _driveId, StringComparison.Ordinal))
                {
                    try
                    {
                        var driveInfo = await _service.Drives.Get(_driveId).ExecuteAsync(ct);
                        if (!string.IsNullOrWhiteSpace(driveInfo.Name)) rootName = driveInfo.Name;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Drives.Get okunamadı. DriveId: {DriveId}", _driveId);
                    }
                }

                steps.Add($"Kök klasöre erişildi: {rootName}");

                var testFolderName = $"_FAROS_TEST_{DateTime.UtcNow:yyyyMMdd_HHmmss}";
                var folderMeta = new DriveFile
                {
                    Name = testFolderName,
                    MimeType = FolderMimeType,
                    Parents = new List<string> { _rootFolderId },
                    AppProperties = new Dictionary<string, string>
                    {
                        [TestArtifactPropertyKey] = "true",
                        ["farosTestCreatedUtc"] = DateTime.UtcNow.ToString("O")
                    }
                };

                var createFolderReq = _service.Files.Create(folderMeta);
                createFolderReq.SupportsAllDrives = true;
                createFolderReq.Fields = "id, name, mimeType, webViewLink, appProperties";
                var createdFolder = await createFolderReq.ExecuteAsync(ct);
                testFolderId = createdFolder.Id;
                steps.Add($"Test klasörü oluşturuldu: {testFolderName}");

                var marker = Guid.NewGuid().ToString("N");
                var expectedContent =
                    $"Faros Drive Write/Read Test\nTenant: {tenantLabel ?? "-"}\nUtc: {DateTime.UtcNow:O}\nMarker: {marker}";

                var testFileMeta = new DriveFile
                {
                    Name = "test.txt",
                    Parents = new List<string> { testFolderId },
                    MimeType = "text/plain",
                    AppProperties = new Dictionary<string, string>
                    {
                        [TestArtifactPropertyKey] = "true"
                    }
                };

                using (var uploadStream = new MemoryStream(Encoding.UTF8.GetBytes(expectedContent)))
                {
                    var uploadReq = _service.Files.Create(testFileMeta, uploadStream, "text/plain");
                    uploadReq.SupportsAllDrives = true;
                    uploadReq.Fields = "id, name, mimeType, size, webViewLink, appProperties";

                    var uploadProgress = await uploadReq.UploadAsync(ct);
                    if (uploadProgress.Status != UploadStatus.Completed)
                    {
                        if (uploadProgress.Exception is GoogleApiException gex) throw gex;
                        throw new InvalidOperationException(
                            $"test.txt yüklenemedi ({uploadProgress.Status}): {uploadProgress.Exception?.Message}",
                            uploadProgress.Exception);
                    }

                    var uploadedFile = uploadReq.ResponseBody
                        ?? throw new InvalidOperationException("test.txt yüklendi ancak Google Drive dosya bilgisi döndürmedi.");
                    testFileId = uploadedFile.Id;
                    steps.Add("test.txt dosyası yüklendi.");

                    var downloadReq = _service.Files.Get(testFileId);
                    downloadReq.SupportsAllDrives = true;
                    using var readStream = new MemoryStream();
                    var downloadProgress = await downloadReq.DownloadAsync(readStream, ct);
                    if (downloadProgress.Status != DownloadStatus.Completed)
                    {
                        if (downloadProgress.Exception != null) throw downloadProgress.Exception;
                        throw new InvalidOperationException($"test.txt geri okunamadı ({downloadProgress.Status}).");
                    }

                    readStream.Position = 0;
                    using var reader = new StreamReader(readStream, Encoding.UTF8);
                    var actualContent = await reader.ReadToEndAsync(ct);
                    bool contentVerified = string.Equals(actualContent, expectedContent, StringComparison.Ordinal);
                    steps.Add(contentVerified
                        ? "test.txt geri okundu ve içerik doğrulandı."
                        : "test.txt geri okundu ancak içerik eşleşmedi.");

                    bool cleanedUp = false;
                    string cleanupMode = "kept";

                    if (!keepArtifacts)
                    {
                        await DeleteOrTrashWithFallbackAsync(testFileId, ct);
                        cleanupMode = await DeleteOrTrashWithFallbackAsync(testFolderId, ct);
                        cleanedUp = true;
                        steps.Add(cleanupMode == "trashed"
                            ? "Test klasörü ve dosyası çöp kutusuna taşındı."
                            : "Test klasörü ve dosyası kalıcı olarak silindi.");
                    }
                    else
                    {
                        steps.Add("Test klasörü Drive'da bırakıldı (isteğe bağlı olarak 'Testi Sil' ile temizlenebilir).");
                    }

                    sw.Stop();

                    var folderUrl = !string.IsNullOrWhiteSpace(createdFolder.WebViewLink)
                        ? createdFolder.WebViewLink
                        : $"https://drive.google.com/drive/folders/{testFolderId}";
                    var fileUrl = !string.IsNullOrWhiteSpace(uploadedFile.WebViewLink)
                        ? uploadedFile.WebViewLink
                        : $"https://drive.google.com/file/d/{testFileId}/view";

                    return new DriveWriteTestResult
                    {
                        Success = contentVerified,
                        RootFolderId = _rootFolderId,
                        RootName = rootName,
                        DriveId = _driveId,
                        ServiceAccountEmail = _serviceAccountEmail,
                        TestFolderId = testFolderId,
                        TestFolderName = testFolderName,
                        TestFolderUrl = folderUrl,
                        TestFileId = testFileId,
                        TestFileName = uploadedFile.Name,
                        TestFileUrl = fileUrl,
                        ContentVerified = contentVerified,
                        KeepArtifacts = keepArtifacts,
                        CleanedUp = cleanedUp,
                        CleanupMode = cleanupMode,
                        DurationMs = sw.ElapsedMilliseconds,
                        Steps = steps,
                        Message = contentVerified
                            ? (keepArtifacts
                                ? "Klasör oluşturma, dosya yazma ve geri okuma doğrulandı; test klasörü Drive'da bırakıldı."
                                : "Klasör oluşturma, dosya yazma, geri okuma ve temizleme başarıyla doğrulandı.")
                            : "Dosya içeriği doğrulaması başarısız oldu."
                    };
                }
            }
            catch
            {
                if (!keepArtifacts && !string.IsNullOrWhiteSpace(testFolderId))
                {
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(testFileId))
                            await DeleteOrTrashWithFallbackAsync(testFileId, CancellationToken.None);
                        await DeleteOrTrashWithFallbackAsync(testFolderId, CancellationToken.None);
                    }
                    catch (Exception cleanupEx)
                    {
                        _logger.LogWarning(cleanupEx, "Hata sonrası test klasörü temizlenemedi. FolderId: {FolderId}", testFolderId);
                    }
                }
                throw;
            }
        }

        // 15. YALNIZCA farosTestArtifact="true" DAMGALI TEST KLASÖRLERİNİ TEMİZLE
        public async Task<DriveTestCleanupResult> CleanupTestArtifactsAsync(
            string folderId = null,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            string driveId = await ResolveDriveIdAsync(ct);

            var result = new DriveTestCleanupResult { Success = true };

            if (!string.IsNullOrWhiteSpace(folderId))
            {
                string targetId = folderId.Trim();
                DriveFile meta;
                try
                {
                    var getReq = _service.Files.Get(targetId);
                    getReq.SupportsAllDrives = true;
                    getReq.Fields = "id, name, mimeType, parents, trashed, appProperties";
                    meta = await getReq.ExecuteAsync(ct);
                }
                catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
                {
                    return result;
                }

                bool isTestArtifact = meta.AppProperties != null
                    && meta.AppProperties.TryGetValue(TestArtifactPropertyKey, out var flag)
                    && string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase);

                bool isDirectChild = meta.Parents != null
                    && meta.Parents.Any(p => string.Equals(p, _rootFolderId, StringComparison.Ordinal));

                if (meta.MimeType != FolderMimeType || !isTestArtifact || !isDirectChild)
                {
                    throw new InvalidOperationException(
                        "Güvenlik kontrolü: belirtilen klasör bir Faros test klasörü değil veya bu tenant kök klasörüne ait değil.");
                }

                result.FoundCount = 1;
                if (meta.Trashed == true)
                {
                    result.Items.Add(new DriveCleanupItemResult { Id = meta.Id, Name = meta.Name, Action = "already_trashed" });
                    return result;
                }

                var action = await DeleteOrTrashWithFallbackAsync(meta.Id, ct);
                RecordCleanupItem(result, meta.Id, meta.Name, action);
                return result;
            }

            var targets = new List<DriveFile>();
            string pageToken = null;
            do
            {
                var listReq = _service.Files.List();
                ApplySharedDriveScope(listReq, driveId);
                listReq.PageSize = 100;
                listReq.PageToken = pageToken;
                listReq.Q = $"'{EscapeDriveQueryValue(_rootFolderId)}' in parents and mimeType = '{FolderMimeType}' and trashed = false " +
                            $"and appProperties has {{ key='{TestArtifactPropertyKey}' and value='true' }}";
                listReq.Fields = "nextPageToken, files(id, name)";
                var response = await listReq.ExecuteAsync(ct);
                if (response.Files != null) targets.AddRange(response.Files);
                pageToken = response.NextPageToken;
            }
            while (!string.IsNullOrEmpty(pageToken));

            result.FoundCount = targets.Count;
            foreach (var folder in targets)
            {
                var action = await DeleteOrTrashWithFallbackAsync(folder.Id, ct);
                RecordCleanupItem(result, folder.Id, folder.Name, action);
            }

            return result;
        }

        private static void RecordCleanupItem(DriveTestCleanupResult result, string id, string name, string action)
        {
            result.Items.Add(new DriveCleanupItemResult { Id = id, Name = name, Action = action });
            if (action == "deleted") result.DeletedCount++;
            else if (action == "trashed") result.TrashedCount++;
        }

        // 16. drive-root-presets.json KATALOĞUNU OKU
        public static DriveRootPresetsCatalog LoadRootPresets(string presetsFilePath)
        {
            if (string.IsNullOrWhiteSpace(presetsFilePath) || !System.IO.File.Exists(presetsFilePath))
                throw new FileNotFoundException("drive-root-presets.json bulunamadı.", presetsFilePath);

            var json = System.IO.File.ReadAllText(presetsFilePath);
            var raw = JsonSerializer.Deserialize<DriveRootPresetsFileRaw>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? throw new InvalidOperationException("drive-root-presets.json okunamadı.");

            var commonFolders = NormalizePresetFolders(raw.CommonFolders);
            var commonKeys = new HashSet<string>(commonFolders.Select(f => f.Key), StringComparer.OrdinalIgnoreCase);

            var businessTypes = new List<DriveBusinessTypeOptionDto>();
            var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (raw.BusinessTypes != null)
            {
                foreach (var bt in raw.BusinessTypes)
                {
                    if (bt == null || string.IsNullOrWhiteSpace(bt.Code)) continue;

                    var code = bt.Code.Trim();
                    if (!seenCodes.Add(code)) continue;

                    var folders = NormalizePresetFolders(bt.Folders);
                    var uniqueExtraCount = folders.Count(f => !commonKeys.Contains(f.Key));

                    businessTypes.Add(new DriveBusinessTypeOptionDto
                    {
                        Code = code,
                        Label = string.IsNullOrWhiteSpace(bt.Label) ? code : bt.Label.Trim(),
                        FolderCount = folders.Count,
                        TotalFolderCount = commonFolders.Count + uniqueExtraCount,
                        Folders = folders
                    });
                }
            }

            if (commonFolders.Count == 0 && businessTypes.Count == 0)
            {
                throw new InvalidOperationException(
                    "drive-root-presets.json beklenen şemada değil (commonFolders / businessTypes boş).");
            }

            return new DriveRootPresetsCatalog
            {
                Version = raw.Version > 0 ? raw.Version : 1,
                CommonFolders = commonFolders,
                BusinessTypes = businessTypes
            };
        }

        // 17. drive-root-presets.json SENKRONU
        public async Task<DriveSyncPresetsResult> SyncRootPresetsAsync(
            string presetsFilePath,
            string businessTypeCode = null,
            CancellationToken ct = default)
        {
            EnsureInitialized();
            var catalog = LoadRootPresets(presetsFilePath);

            bool usedFallback = false;
            DriveBusinessTypeOptionDto selectedType;

            if (string.IsNullOrWhiteSpace(businessTypeCode))
            {
                usedFallback = true;
                selectedType = catalog.BusinessTypes.FirstOrDefault(
                    b => string.Equals(b.Code, GeneralBusinessTypeCode, StringComparison.OrdinalIgnoreCase))
                    ?? new DriveBusinessTypeOptionDto
                    {
                        Code = GeneralBusinessTypeCode,
                        Label = "General Company",
                        Folders = new List<DrivePresetFolderDto>()
                    };
            }
            else
            {
                var trimmed = businessTypeCode.Trim();
                selectedType = catalog.BusinessTypes.FirstOrDefault(
                    b => string.Equals(b.Code, trimmed, StringComparison.OrdinalIgnoreCase));

                if (selectedType == null)
                {
                    var validCodes = string.Join(", ", catalog.BusinessTypes.Select(b => b.Code));
                    throw new InvalidOperationException(
                        $"Geçersiz BusinessTypeTag değeri: '{trimmed}'. Geçerli değerler: {validCodes}");
                }
            }

            var mergedFolders = new List<DrivePresetFolderDto>();
            var addedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in catalog.CommonFolders.Concat(selectedType.Folders))
            {
                if (addedKeys.Add(item.Key))
                    mergedFolders.Add(item);
            }

            var synced = new List<GoogleDriveItemResult>();
            foreach (var item in mergedFolders)
            {
                synced.Add(await EnsurePresetFolderAsync(item.Name, _rootFolderId, item.Key, ct: ct));
            }

            return new DriveSyncPresetsResult
            {
                BusinessTypeCode = selectedType.Code,
                BusinessTypeLabel = selectedType.Label,
                UsedFallback = usedFallback,
                CreatedCount = synced.Count(x => x.CreatedNew),
                ExistingCount = synced.Count(x => !x.CreatedNew),
                TotalCount = synced.Count,
                Folders = synced
            };
        }


        private static List<DrivePresetFolderDto> NormalizePresetFolders(List<DriveRootPresetItemRaw> rawItems)
        {
            var list = new List<DrivePresetFolderDto>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (rawItems == null) return list;

            foreach (var item in rawItems)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Key) || string.IsNullOrWhiteSpace(item.Name))
                    continue;

                var key = item.Key.Trim();
                if (!seen.Add(key)) continue;

                list.Add(new DrivePresetFolderDto
                {
                    Key = key,
                    Name = item.Name.Trim()
                });
            }

            return list;
        }

        private static GoogleDriveItemResult MapDriveItem(DriveFile f, bool createdNew) => new()
        {
            Id = f.Id,
            Name = f.Name,
            MimeType = f.MimeType,
            WebViewLink = f.WebViewLink,
            Size = f.Size,
            CreatedNew = createdNew,
            AppProperties = f.AppProperties
        };

        private sealed class DriveRootPresetsFileRaw
        {
            public int Version { get; set; }
            public List<DriveRootPresetItemRaw> CommonFolders { get; set; } = new();
            public List<DriveBusinessTypeRaw> BusinessTypes { get; set; } = new();
        }

        private sealed class DriveBusinessTypeRaw
        {
            public string Code { get; set; }
            public string Label { get; set; }
            public List<DriveRootPresetItemRaw> Folders { get; set; } = new();
        }

        private sealed class DriveRootPresetItemRaw
        {
            public string Key { get; set; }
            public string Name { get; set; }
        }
    }
}