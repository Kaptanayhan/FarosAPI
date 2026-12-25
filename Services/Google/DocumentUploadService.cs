using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.BusinessObjects;
using Microsoft.AspNetCore.Http;

namespace FarosAPI.WebApi.Services.Google
{
    public class DocumentUploadService
    {
        private readonly DocumentStorageService _storageService;
        private readonly GoogleDriveService _driveService;
        private readonly IObjectSpaceFactory _objectSpaceFactory;

        public DocumentUploadService(
            DocumentStorageService storageService,
            GoogleDriveService driveService,
            IObjectSpaceFactory objectSpaceFactory)
        {
            _storageService = storageService;
            _driveService = driveService;
            _objectSpaceFactory = objectSpaceFactory;
        }

        public async Task<ManagedDocument> UploadForOwnerAsync(
            object ownerEntity,
            IFormFile file,
            string documentType,
            string ruleKey = "Default",
            string subFolderPath = null,
            string customFileName = null,
            DateTime? issueDate = null,
            DateTime? expiryDate = null,
            bool makePublicThumbnail = false,
            CancellationToken ct = default)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("Yüklenecek dosya boş.");

            var entityType = ownerEntity.GetType();
            var ownerOid = (Guid)(entityType.GetProperty("Oid")?.GetValue(ownerEntity) ?? Guid.Empty);

            // 1. Owner ana klasörünü bul / yoksa oluştur (EntityStorageFolder cache'li)
            string targetFolderId = await _storageService.EnsurePathAsync(ownerEntity, ruleKey, ct);

            // 2. Opsiyonel alt klasör (örn: "Passports" veya "Certificates/2026")
            if (!string.IsNullOrWhiteSpace(subFolderPath))
            {
                var parts = subFolderPath.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var part in parts)
                {
                    var cleanPart = Regex.Replace(part.Trim(), @"\s+", " ");
                    var sub = await _driveService.EnsurePresetFolderAsync(
                        cleanPart,
                        parentFolderId: targetFolderId,
                        presetKey: null,
                        ct: ct);
                    targetFolderId = sub.Id;
                }
            }

            // 3. Dosya rename (uzantıyı koruyarak)
            string ext = Path.GetExtension(file.FileName);
            string baseName = !string.IsNullOrWhiteSpace(customFileName)
                ? Path.GetFileNameWithoutExtension(customFileName)
                : $"{documentType}_{DateTime.UtcNow:yyyyMMdd_HHmmss}";

            string storedFileName = SanitizeFileName(baseName) + ext;

            // 4. Google Drive'a yükle
            using var stream = file.OpenReadStream();
            var uploaded = await _driveService.UploadFileAsync(
                targetFolderId,    // 1. parentFolderId
                stream,            // 2. content
                storedFileName,    // 3. fileName
                file.ContentType,  // 4. contentType
                null,              // 5. appProperties
                ct);               // 6. ct

            // 4B. İstenirse (avatar / imza vb.) anyone/reader izni verip thumbnail URL al
            string driveFileUrl = $"https://drive.google.com/file/d/{uploaded.Id}/view";
            if (makePublicThumbnail)
            {
                driveFileUrl = await _driveService.MakeFilePublicAndGetThumbnailUrlAsync(uploaded.Id, 400, ct);
            }

            // 5. DB'ye ManagedDocument olarak kaydet
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(ManagedDocument));
            var doc = os.CreateObject<ManagedDocument>();
            doc.OwnerEntityName = entityType.Name;
            doc.OwnerOid = ownerOid;
            doc.DocumentType = documentType;
            doc.OriginalFileName = file.FileName;
            doc.StoredFileName = storedFileName;
            doc.DriveFolderId = targetFolderId;
            doc.DriveFileId = uploaded.Id;
            doc.DriveFileUrl = driveFileUrl;
            doc.MimeType = file.ContentType;
            doc.FileSizeBytes = file.Length;
            doc.IssueDate = issueDate;
            doc.ExpiryDate = expiryDate;
            doc.OcrStatus = "Pending";
            doc.UploadedAtUtc = DateTime.UtcNow;

            os.CommitChanges();
            return doc;
        }

        public async Task DeleteAsync(Guid documentOid, CancellationToken ct = default)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(ManagedDocument));
            var doc = os.GetObjectByKey<ManagedDocument>(documentOid);
            if (doc == null)
                throw new KeyNotFoundException("Doküman bulunamadı.");

            // 1. Google Drive'dan sil (dosya Drive'da zaten silinmişse DB temizliğini engelleme)
            if (!string.IsNullOrWhiteSpace(doc.DriveFileId))
            {
                try
                {
                    await _driveService.DeleteFileAsync(doc.DriveFileId, ct);
                }
                catch (Exception)
                {
                    // Drive'da bulunamıyorsa (404 vb.) DB'den yine de temizle
                }
            }

            // 2. DB'den sil
            os.Delete(doc);
            os.CommitChanges();
        }

        public async Task<ManagedDocument> ArchiveAsync(
            Guid documentOid,
            object ownerEntity,
            string ruleKey = "Default",
            CancellationToken ct = default)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(ManagedDocument));
            var doc = os.GetObjectByKey<ManagedDocument>(documentOid);
            if (doc == null)
                throw new KeyNotFoundException("Doküman bulunamadı.");

            if (doc.IsArchived)
                return doc;

            // 1. Owner ana klasörünü bul (EntityStorageFolder cache'li)
            string ownerFolderId = await _storageService.EnsurePathAsync(ownerEntity, ruleKey, ct);

            // 2. Owner klasörünün altında "Archive" klasörünü bul / yoksa aç
            var archiveFolder = await _driveService.EnsurePresetFolderAsync(
                "Archive",
                parentFolderId: ownerFolderId,
                presetKey: null,
                ct: ct);

            // 3. Dosyayı Drive'da Archive klasörüne taşı
            if (!string.IsNullOrWhiteSpace(doc.DriveFileId))
            {
                await _driveService.MoveFileAsync(
                    doc.DriveFileId,
                    newParentFolderId: archiveFolder.Id,
                    ct: ct);
            }

            // 4. DB kaydını güncelle
            doc.DriveFolderId = archiveFolder.Id;
            doc.IsArchived = true;
            doc.ArchivedAtUtc = DateTime.UtcNow;
            os.CommitChanges();

            return doc;
        }

        public async Task<List<object>> GetOwnerSubFoldersAsync(
            object ownerEntity,
            string ruleKey = "Default",
            CancellationToken ct = default)
        {
            // 1. Owner ana klasörünü bul (EntityStorageFolder cache'li)
            string ownerFolderId = await _storageService.EnsurePathAsync(ownerEntity, ruleKey, ct);

            // 2. Drive'daki öğeleri al, sadece klasörleri ve "Archive" olmayanları filtrele
            var items = await _driveService.GetFilesAsync(ownerFolderId, ct);

            var folders = items
                .Where(f => f.MimeType == "application/vnd.google-apps.folder"
                            && !string.Equals(f.Name, "Archive", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Select(f => (object)new
                {
                    id = f.Id,
                    name = f.Name,
                    path = f.Name,
                    webViewLink = f.WebViewLink
                })
                .ToList();

            return folders;
        }

        private static string SanitizeFileName(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "Document";
            var invalid = new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };
            var clean = string.Concat(input.Trim().Select(c => invalid.Contains(c) ? '_' : c));
            return Regex.Replace(clean, @"\s+", "_").Trim('_');
        }
    }
}