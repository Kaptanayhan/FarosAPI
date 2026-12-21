// Path: FarosAPI.WebApi/Services/Google/GoogleDriveService.cs
using DevExpress.ExpressApp;
using FarosAPI.WebApi.HostAdmin.Host;
using FarosAPI.WebApi.HostAdmin.Services;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Docs.v1;
using Google.Apis.Docs.v1.Data;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DevExpress.ExpressApp.MultiTenancy;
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

    public class GoogleDriveService
    {
        private DriveService _service;
        private DocsService _docsService;
        private readonly ITenantProvider _contextService; // Farklı namespace'teyse using ekle
        private readonly IGoogleCredentialProvider _credentialProvider;
        private readonly ILogger<GoogleDriveService> _logger;
        private string _rootFolderId;

        public string RootFolderId => _rootFolderId;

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

            try
            {
                _rootFolderId = tenant.DriveRootFolderId.Trim();
                string json = _credentialProvider.GetServiceAccountJson(tenant.Oid);

                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
                var credential = GoogleCredential.FromStream(stream)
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
                _service = null;
                _docsService = null;
                _logger.LogError(ex, "Google servisleri başlatılamadı. TenantId: {TenantId}", tenant.Oid);
                throw new InvalidOperationException($"Google servisleri başlatılamadı: {ex.Message}", ex);
            }
        }

        private static string EscapeDriveQueryValue(string value)
            => value.Replace("\\", "\\\\").Replace("'", "\\'");

        // 1. METİN ALANLARINI BİRLEŞTİR
        public async Task MergeTextFieldsAsync(string fileId, Dictionary<string, string> values)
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
            await _docsService.Documents.BatchUpdate(batchUpdate, fileId).ExecuteAsync();
        }

        // 2. RESİMLERİ BİRLEŞTİR (TEMP dosyayı işlem bitince otomatik siler)
        public async Task MergeImageFieldsAsync(string fileId, string placeholder, byte[] imageBytes, string parentFolderId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId) || string.IsNullOrWhiteSpace(placeholder) || imageBytes == null || imageBytes.Length == 0)
                return;

            string objectId = await FindInlineObjectByAltTitleAsync(fileId, placeholder);
            if (string.IsNullOrEmpty(objectId))
                throw new InvalidOperationException($"Doküman içinde '{placeholder}' isimli resim alanı (Alt Text) bulunamadı.");

            var (tempFileId, imageUrl) = await UploadTempImageForDocsAsync(imageBytes, parentFolderId, $"{placeholder}.png");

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
                    .ExecuteAsync();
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
        public async Task<string> CopyFileAsync(string fileId, string newName, string targetFolderId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId)) throw new ArgumentException("Kaynak dosya ID boş olamaz.", nameof(fileId));
            if (string.IsNullOrWhiteSpace(targetFolderId)) throw new ArgumentException("Hedef klasör ID boş olamaz.", nameof(targetFolderId));

            var driveFile = new DriveFile
            {
                Name = newName,
                Parents = new List<string> { targetFolderId }
            };

            var request = _service.Files.Copy(driveFile, fileId);
            request.SupportsAllDrives = true;
            request.Fields = "id";

            var result = await request.ExecuteAsync();
            return result.Id;
        }

        // 4. KLASÖR OLUŞTUR / BUL
        public async Task<string> GetOrCreateFolderAsync(string folderName, string parentFolderId = null)
        {
            EnsureInitialized();

            if (string.IsNullOrWhiteSpace(folderName))
                throw new ArgumentException("Klasör adı boş olamaz.", nameof(folderName));

            string cleanName = folderName.Trim();
            string actualParentId = string.IsNullOrWhiteSpace(parentFolderId) ? _rootFolderId : parentFolderId.Trim();

            if (string.IsNullOrWhiteSpace(actualParentId) || actualParentId == ".")
                throw new InvalidOperationException("Klasör oluşturulacak Parent ID bulunamadı.");

            string escapedName = EscapeDriveQueryValue(cleanName);
            string escapedParentId = EscapeDriveQueryValue(actualParentId);

            try
            {
                var listRequest = _service.Files.List();
                listRequest.Q = $"name = '{escapedName}' and '{escapedParentId}' in parents and mimeType = 'application/vnd.google-apps.folder' and trashed = false";
                listRequest.Fields = "files(id, name)";
                listRequest.PageSize = 10;
                listRequest.SupportsAllDrives = true;
                listRequest.IncludeItemsFromAllDrives = true;

                var result = await listRequest.ExecuteAsync();
                var existing = result.Files?.FirstOrDefault();
                if (existing != null) return existing.Id;

                var newFolder = new DriveFile
                {
                    Name = cleanName,
                    MimeType = "application/vnd.google-apps.folder",
                    Parents = new List<string> { actualParentId }
                };

                var createRequest = _service.Files.Create(newFolder);
                createRequest.SupportsAllDrives = true;
                createRequest.Fields = "id";

                var created = await createRequest.ExecuteAsync();
                return created.Id;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Drive klasör hatası. Name: {FolderName}, ParentId: {ParentId}", cleanName, actualParentId);
                throw new InvalidOperationException($"Drive klasör hatası ('{cleanName}'): {ex.Message}", ex);
            }
        }

        // 5. KLASÖRDEKİ DOSYALARI LİSTELE (Pagination destekli)
        public async Task<List<GoogleDriveFile>> GetFilesAsync(string folderId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId)) return new List<GoogleDriveFile>();

            var files = new List<GoogleDriveFile>();
            string escapedFolderId = EscapeDriveQueryValue(folderId.Trim());
            string pageToken = null;

            try
            {
                do
                {
                    var request = _service.Files.List();
                    request.Q = $"'{escapedFolderId}' in parents and trashed = false";
                    request.Fields = "nextPageToken, files(id, name, size, mimeType, webViewLink)";
                    request.PageSize = 100;
                    request.PageToken = pageToken;
                    request.SupportsAllDrives = true;
                    request.IncludeItemsFromAllDrives = true;

                    var response = await request.ExecuteAsync();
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

        // 6. ŞABLONLARI ALT KLASÖRLERLE BİRLİKTE TARA (Pagination destekli)
        public async Task<List<GoogleDriveFile>> GetAllGoogleTemplatesRecursiveAsync(string folderId, string currentFolderName = null)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId)) return new List<GoogleDriveFile>();

            var allFiles = new List<GoogleDriveFile>();
            string escapedFolderId = EscapeDriveQueryValue(folderId.Trim());
            string folderLabel = string.IsNullOrWhiteSpace(currentFolderName) ? "TEMPLATES" : currentFolderName;

            try
            {
                // Dosyalar (Docs + Sheets)
                string filePageToken = null;
                do
                {
                    var fileRequest = _service.Files.List();
                    fileRequest.Q = $"'{escapedFolderId}' in parents and trashed = false and (" +
                                    "mimeType = 'application/vnd.google-apps.document' or " +
                                    "mimeType = 'application/vnd.google-apps.spreadsheet')";
                    fileRequest.Fields = "nextPageToken, files(id, name, mimeType, webViewLink)";
                    fileRequest.PageSize = 100;
                    fileRequest.PageToken = filePageToken;
                    fileRequest.SupportsAllDrives = true;
                    fileRequest.IncludeItemsFromAllDrives = true;

                    var result = await fileRequest.ExecuteAsync();
                    if (result.Files != null)
                    {
                        foreach (var f in result.Files)
                        {
                            allFiles.Add(new GoogleDriveFile
                            {
                                Id = f.Id,
                                Name = f.Name,
                                ParentId = folderId,
                                ParentName = folderLabel,
                                MimeType = f.MimeType,
                                WebViewLink = f.WebViewLink
                            });
                        }
                    }

                    filePageToken = result.NextPageToken;
                }
                while (!string.IsNullOrEmpty(filePageToken));

                // Alt klasörler
                string folderPageToken = null;
                do
                {
                    var folderRequest = _service.Files.List();
                    folderRequest.Q = $"'{escapedFolderId}' in parents and mimeType = 'application/vnd.google-apps.folder' and trashed = false";
                    folderRequest.Fields = "nextPageToken, files(id, name)";
                    folderRequest.PageSize = 100;
                    folderRequest.PageToken = folderPageToken;
                    folderRequest.SupportsAllDrives = true;
                    folderRequest.IncludeItemsFromAllDrives = true;

                    var folders = await folderRequest.ExecuteAsync();
                    if (folders.Files != null)
                    {
                        foreach (var subFolder in folders.Files)
                        {
                            var subFiles = await GetAllGoogleTemplatesRecursiveAsync(subFolder.Id, subFolder.Name);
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
                _logger.LogError(ex, "Google şablon tarama hatası. FolderId: {FolderId}", folderId);
                throw;
            }
        }

        // 7. METİN PLACEHOLDER TARAMA
        public async Task<List<string>> GetDocumentPlaceholdersAsync(string fileId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId)) return new List<string>();

            try
            {
                var request = _service.Files.Export(fileId, "text/plain");
                using var stream = new MemoryStream();
                await request.DownloadAsync(stream);
                stream.Position = 0;

                using var reader = new StreamReader(stream);
                string content = await reader.ReadToEndAsync();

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

        // 8. GÖRSEL PLACEHOLDER BULMA & LİSTELEME
        public async Task<string> FindInlineObjectByAltTitleAsync(string documentId, string altTitle)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(documentId) || string.IsNullOrWhiteSpace(altTitle)) return null;

            var doc = await _docsService.Documents.Get(documentId).ExecuteAsync();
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

        public async Task<List<string>> GetImageAltTitlesAsync(string fileId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId)) return new List<string>();

            var titles = new List<string>();
            try
            {
                var doc = await _docsService.Documents.Get(fileId).ExecuteAsync();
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

        // 9. GEÇİCİ RESİM YÜKLEME VE SİLME
        public async Task<(string FileId, string DownloadUrl)> UploadTempImageForDocsAsync(
            byte[] imageBytes,
            string parentFolderId,
            string fileName = "TEMP_IMAGE.png")
        {
            EnsureInitialized();
            if (imageBytes == null || imageBytes.Length == 0)
                throw new ArgumentException("Görsel içeriği boş olamaz.", nameof(imageBytes));

            string actualParentId = string.IsNullOrWhiteSpace(parentFolderId) ? _rootFolderId : parentFolderId.Trim();
            string tempFolderId = await GetOrCreateFolderAsync("TEMP", actualParentId);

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

                var progress = await uploadRequest.UploadAsync();
                if (progress.Exception != null) throw progress.Exception;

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
                await permReq.ExecuteAsync();

                return (uploadedFileId, $"https://drive.google.com/uc?export=download&id={uploadedFileId}");
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(uploadedFileId))
                {
                    await TryDeleteFileAsync(uploadedFileId);
                }

                _logger.LogError(ex, "Geçici görsel yükleme hatası. ParentId: {ParentId}", actualParentId);
                throw new InvalidOperationException($"Drive geçici görsel yükleme hatası: {ex.Message}", ex);
            }
        }

        public async Task DeleteFileAsync(string fileId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId)) return;

            var deleteRequest = _service.Files.Delete(fileId);
            deleteRequest.SupportsAllDrives = true;
            await deleteRequest.ExecuteAsync();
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

        // 10. YETKİ VER / SİL / KONTROL ET (Permission.Id döner, Ortak Drive destekli)
        public async Task<string> GrantAccessByIdAsync(string folderId, string userEmail, string role = "writer")
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(folderId)) throw new ArgumentException("Klasör ID boş olamaz.", nameof(folderId));
            if (string.IsNullOrWhiteSpace(userEmail)) throw new ArgumentException("Kullanıcı e-posta adresi boş olamaz.", nameof(userEmail));

            try
            {
                var permission = new DrivePermission
                {
                    Role = role,
                    Type = "user",
                    EmailAddress = userEmail.Trim()
                };

                var request = _service.Permissions.Create(permission, folderId);
                request.SendNotificationEmail = false;
                request.SupportsAllDrives = true;
                request.Fields = "id";

                var created = await request.ExecuteAsync();
                return created.Id;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Drive yetki verme hatası. FolderId: {FolderId}, Email: {Email}", folderId, userEmail);
                throw;
            }
        }

        public async Task<bool> RevokeAccessByIdAsync(string fileId, string permissionId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(fileId) || string.IsNullOrWhiteSpace(permissionId))
                return false;

            try
            {
                var request = _service.Permissions.Delete(fileId, permissionId);
                request.SupportsAllDrives = true;
                await request.ExecuteAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Drive erişim kaldırma hatası. FileId: {FileId}, PermissionId: {PermissionId}", fileId, permissionId);
                return false;
            }
        }

        public async Task<string> GetPermissionIdByEmailAsync(string folderId, string userEmail)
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
                    var request = _service.Permissions.List(folderId);
                    request.Fields = "nextPageToken, permissions(id, emailAddress)";
                    request.PageSize = 100;
                    request.PageToken = pageToken;
                    request.SupportsAllDrives = true;

                    var response = await request.ExecuteAsync();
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

        public async Task<bool> CheckAccessByIdAsync(string folderId, string userEmail)
        {
            try
            {
                return !string.IsNullOrEmpty(await GetPermissionIdByEmailAsync(folderId, userEmail));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Drive yetki kontrolü başarısız. FolderId: {FolderId}, Email: {Email}", folderId, userEmail);
                return false;
            }
        }
    }
}