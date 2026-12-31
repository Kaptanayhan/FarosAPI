using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.BusinessObjects.Attributes;
using FarosAPI.WebApi.Modules.ENDORSEMENT.Entities;
using FarosAPI.WebApi.Modules.ENDORSEMENT.Services;
using FarosAPI.WebApi.Services.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FarosAPI.WebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/documents")]
    public class DocumentsController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;
        private readonly DocumentUploadService _uploadService;

        public DocumentsController(
            IObjectSpaceFactory objectSpaceFactory,
            DocumentUploadService uploadService)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _uploadService = uploadService;
        }

        [HttpPost("upload/{entityName}/{entityOid}")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Upload(
            string entityName,
            Guid entityOid,
            [FromForm] UploadDocumentRequest req,
            CancellationToken ct = default)
        {
            if (req.File == null || req.File.Length == 0)
                return BadRequest(new { message = "Yüklenecek dosya boş." });

            var entityType = typeof(FolderEnabledAttribute).Assembly.GetTypes()
                .FirstOrDefault(t => t.Name.Equals(entityName, StringComparison.OrdinalIgnoreCase)
                                     && t.GetCustomAttribute<FolderEnabledAttribute>() != null);

            if (entityType == null)
                return NotFound($"'{entityName}' için klasör özelliği aktif değil.");

            using var os = _objectSpaceFactory.CreateObjectSpace(entityType);
            var entity = os.GetObjectByKey(entityType, entityOid);

            if (entity == null)
                return NotFound($"{entityName} kaydı bulunamadı.");

            try
            {
                var docType = string.IsNullOrWhiteSpace(req.DocumentType) ? "General" : req.DocumentType.Trim();
                var ruleKey = string.IsNullOrWhiteSpace(req.RuleKey) ? "Default" : req.RuleKey;

                // Dinamik: archivePrevious=true gönderilirse aynı sahip + aynı documentType'taki aktif kayıtları arşive taşı
                if (req.ArchivePrevious)
                {
                    using var docOs = _objectSpaceFactory.CreateObjectSpace(typeof(ManagedDocument));
                    var oldDocs = docOs.GetObjectsQuery<ManagedDocument>()
                        .Where(d => d.OwnerEntityName == entityName
                                    && d.OwnerOid == entityOid
                                    && d.DocumentType == docType
                                    && !d.IsArchived)
                        .Select(d => d.Oid)
                        .ToList();

                    foreach (var oldOid in oldDocs)
                    {
                        await _uploadService.ArchiveAsync(oldOid, entity, ruleKey, ct);
                    }
                }

                var doc = await _uploadService.UploadForOwnerAsync(
                    ownerEntity: entity,
                    file: req.File,
                    documentType: docType,
                    ruleKey: ruleKey,
                    subFolderPath: req.SubFolderPath,
                    customFileName: req.CustomFileName,
                    issueDate: req.IssueDate,
                    expiryDate: req.ExpiryDate,
                    ct: ct);

                // Engine: Endorsement belgesi (END_APPLICATION, END_CRA, END_FT) yüklendiyse tarih ve Status/Stepper otomatik güncellensin
                if (string.Equals(entityName, "Endorsement", StringComparison.OrdinalIgnoreCase))
                {
                    using var endOs = _objectSpaceFactory.CreateObjectSpace(typeof(Endorsement));
                    EndorsementLifecycleEngine.OnDocumentUploaded(endOs, entityOid, doc);
                    endOs.CommitChanges();
                }

                return Ok(new
                {
                    oid = doc.Oid,
                    ownerEntityName = doc.OwnerEntityName,
                    ownerOid = doc.OwnerOid,
                    documentType = doc.DocumentType,
                    documentNumber = doc.DocumentNumber,
                    issuingAuthority = doc.IssuingAuthority,
                    description = doc.Description,
                    originalFileName = doc.OriginalFileName,
                    storedFileName = doc.StoredFileName,
                    driveFolderId = doc.DriveFolderId,
                    driveFileId = doc.DriveFileId,
                    driveFileUrl = doc.DriveFileUrl,
                    ocrStatus = doc.OcrStatus,
                    uploadedAtUtc = doc.UploadedAtUtc
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { code = "RULE_NOT_CONFIGURED", message = ex.Message });
            }
        }

        [HttpGet("owner/{entityName}/{entityOid}")]
        public IActionResult GetByOwner(
            string entityName,
            Guid entityOid,
            [FromQuery] bool includeArchived = false)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(ManagedDocument));

            var query = os.GetObjectsQuery<ManagedDocument>()
                .Where(d => d.OwnerEntityName == entityName && d.OwnerOid == entityOid);

            if (!includeArchived)
                query = query.Where(d => !d.IsArchived);

            var docs = query
                .OrderByDescending(d => d.UploadedAtUtc)
                .Select(d => new
                {
                    oid = d.Oid,
                    documentType = d.DocumentType,
                    documentNumber = d.DocumentNumber,
                    issuingAuthority = d.IssuingAuthority,
                    description = d.Description,
                    originalFileName = d.OriginalFileName,
                    storedFileName = d.StoredFileName,
                    driveFolderId = d.DriveFolderId,
                    driveFileId = d.DriveFileId,
                    driveFileUrl = d.DriveFileUrl,
                    mimeType = d.MimeType,
                    fileSizeBytes = d.FileSizeBytes,
                    issueDate = d.IssueDate,
                    expiryDate = d.ExpiryDate,
                    ocrStatus = d.OcrStatus,
                    isArchived = d.IsArchived,
                    archivedAtUtc = d.ArchivedAtUtc,
                    uploadedAtUtc = d.UploadedAtUtc
                })
                .ToList();

            return Ok(docs);
        }

        [HttpGet("folders/{entityName}/{entityOid}")]
        public async Task<IActionResult> GetOwnerSubFolders(
            string entityName,
            Guid entityOid,
            [FromQuery] string ruleKey = "Default",
            CancellationToken ct = default)
        {
            var entityType = typeof(FolderEnabledAttribute).Assembly.GetTypes()
                .FirstOrDefault(t => t.Name.Equals(entityName, StringComparison.OrdinalIgnoreCase)
                                     && t.GetCustomAttribute<FolderEnabledAttribute>() != null);

            if (entityType == null)
                return NotFound($"'{entityName}' için klasör özelliği aktif değil.");

            using var os = _objectSpaceFactory.CreateObjectSpace(entityType);
            var entity = os.GetObjectByKey(entityType, entityOid);
            if (entity == null)
                return NotFound($"{entityName} kaydı bulunamadı.");

            var folders = await _uploadService.GetOwnerSubFoldersAsync(entity, ruleKey, ct);
            return Ok(folders);
        }

        [HttpPut("{oid}")]
        public IActionResult Update(Guid oid, [FromBody] UpdateDocumentRequest req)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(ManagedDocument));
            var doc = os.GetObjectByKey<ManagedDocument>(oid);
            if (doc == null)
                return NotFound(new { message = "Doküman bulunamadı." });

            if (!string.IsNullOrWhiteSpace(req.DocumentType))
                doc.DocumentType = req.DocumentType.Trim();

            if (req.DocumentNumber != null)
                doc.DocumentNumber = req.DocumentNumber.Trim();

            if (req.IssuingAuthority != null)
                doc.IssuingAuthority = req.IssuingAuthority.Trim();

            if (req.Description != null)
                doc.Description = req.Description.Trim();

            if (!string.IsNullOrWhiteSpace(req.StoredFileName))
                doc.StoredFileName = req.StoredFileName.Trim();

            if (req.IssueDate.HasValue)
                doc.IssueDate = req.IssueDate;

            if (req.ExpiryDate.HasValue)
                doc.ExpiryDate = req.ExpiryDate;

            if (!string.IsNullOrWhiteSpace(req.OcrStatus))
                doc.OcrStatus = req.OcrStatus.Trim();

            if (req.OcrRawJson != null)
                doc.OcrRawJson = req.OcrRawJson;

            os.CommitChanges();

            return Ok(new
            {
                oid = doc.Oid,
                ownerEntityName = doc.OwnerEntityName,
                ownerOid = doc.OwnerOid,
                documentType = doc.DocumentType,
                documentNumber = doc.DocumentNumber,
                issuingAuthority = doc.IssuingAuthority,
                description = doc.Description,
                originalFileName = doc.OriginalFileName,
                storedFileName = doc.StoredFileName,
                driveFolderId = doc.DriveFolderId,
                driveFileId = doc.DriveFileId,
                driveFileUrl = doc.DriveFileUrl,
                issueDate = doc.IssueDate,
                expiryDate = doc.ExpiryDate,
                ocrStatus = doc.OcrStatus,
                ocrRawJson = doc.OcrRawJson,
                isArchived = doc.IsArchived,
                archivedAtUtc = doc.ArchivedAtUtc,
                uploadedAtUtc = doc.UploadedAtUtc
            });
        }

        [HttpPost("{oid}/ocr")]
        public IActionResult TriggerOcr(Guid oid)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(ManagedDocument));
            var doc = os.GetObjectByKey<ManagedDocument>(oid);
            if (doc == null)
                return NotFound(new { message = "Doküman bulunamadı." });

            doc.OcrStatus = "Pending";
            os.CommitChanges();

            return Ok(new
            {
                oid = doc.Oid,
                driveFileId = doc.DriveFileId,
                ocrStatus = doc.OcrStatus,
                ocrRawJson = doc.OcrRawJson,
                message = "OCR işlemi sıraya alındı."
            });
        }

        [HttpDelete("{oid}")]
        public async Task<IActionResult> Delete(Guid oid, CancellationToken ct = default)
        {
            try
            {
                await _uploadService.DeleteAsync(oid, ct);
                return Ok(new { oid, message = "Doküman DB ve Drive üzerinden silindi." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpPost("{oid}/archive")]
        public async Task<IActionResult> Archive(
            Guid oid,
            [FromQuery] string ruleKey = "Default",
            CancellationToken ct = default)
        {
            using var docOs = _objectSpaceFactory.CreateObjectSpace(typeof(ManagedDocument));
            var doc = docOs.GetObjectByKey<ManagedDocument>(oid);
            if (doc == null)
                return NotFound(new { message = "Doküman bulunamadı." });

            var entityType = typeof(FolderEnabledAttribute).Assembly.GetTypes()
                .FirstOrDefault(t => t.Name.Equals(doc.OwnerEntityName, StringComparison.OrdinalIgnoreCase)
                                     && t.GetCustomAttribute<FolderEnabledAttribute>() != null);

            if (entityType == null)
                return NotFound($"'{doc.OwnerEntityName}' için klasör özelliği aktif değil.");

            using var os = _objectSpaceFactory.CreateObjectSpace(entityType);
            var ownerEntity = os.GetObjectByKey(entityType, doc.OwnerOid);
            if (ownerEntity == null)
                return NotFound($"{doc.OwnerEntityName} kaydı bulunamadı.");

            var archived = await _uploadService.ArchiveAsync(oid, ownerEntity, ruleKey, ct);

            return Ok(new
            {
                oid = archived.Oid,
                driveFolderId = archived.DriveFolderId,
                isArchived = archived.IsArchived,
                archivedAtUtc = archived.ArchivedAtUtc,
                message = "Doküman Archive klasörüne taşındı."
            });
        }
    }

    public class UploadDocumentRequest
    {
        public IFormFile File { get; set; }
        public string DocumentType { get; set; } = "General";
        public string RuleKey { get; set; } = "Default";
        public string SubFolderPath { get; set; }
        public string CustomFileName { get; set; }
        public DateTime? IssueDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public bool ArchivePrevious { get; set; } = false;
    }

    public class UpdateDocumentRequest
    {
        public string DocumentType { get; set; }
        public string DocumentNumber { get; set; }
        public string IssuingAuthority { get; set; }
        public string Description { get; set; }
        public string StoredFileName { get; set; }
        public DateTime? IssueDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public string OcrStatus { get; set; }
        public string OcrRawJson { get; set; }
    }
}