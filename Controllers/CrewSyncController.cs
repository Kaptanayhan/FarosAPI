using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Modules.CREW.Entities;
using FarosAPI.WebApi.Services;
using FarosAPI.WebApi.Services.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
#nullable enable
namespace FarosAPI.WebApi.Controllers;

[ApiController]
[Route("api/crew")]
[Authorize]
public class CrewSyncController : ControllerBase
{
    private readonly IObjectSpaceFactory _objectSpaceFactory;
    private readonly UabVerificationService _uabService;
    private readonly DocumentUploadService _uploadService;

    public CrewSyncController(
        IObjectSpaceFactory objectSpaceFactory,
        UabVerificationService uabService,
        DocumentUploadService uploadService)
    {
        _objectSpaceFactory = objectSpaceFactory;
        _uabService = uabService;
        _uploadService = uploadService;
    }

    // 1. Sadece sorgulayıp ham JSON önizleme dönmek için (Yeni Crew oluştururken React'te doldurmak için)
    [HttpPost("verify-uab")]
    public async Task<IActionResult> VerifyUab(
        [FromBody] UabVerifyRequest req,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.IdentityNumber) || string.IsNullOrWhiteSpace(req.WalletNumber))
            return BadRequest("TCKN ve Cüzdan Numarası zorunludur.");

        var json = await _uabService.VerifyWalletRawAsync(req.IdentityNumber, req.WalletNumber, ct);
        return Content(json, "application/json");
    }

    // 2. Kayıtlı Crew için UAB'den çek + Crew güncelle + tüm STCW sertifikalarını ve fotoğrafı kaydet
    [HttpPost("{crewOid:guid}/sync-uab")]
    public async Task<IActionResult> SyncUabDocuments(
        Guid crewOid,
        [FromBody] UabVerifyRequest req,
        CancellationToken ct = default)
    {
        using var os = _objectSpaceFactory.CreateObjectSpace<Crew>();
        var crew = os.GetObjectByKey<Crew>(crewOid);
        if (crew == null)
            return NotFound("Crew kaydı bulunamadı.");

        var identityNo = string.IsNullOrWhiteSpace(req.IdentityNumber) ? crew.IdentityNumber : req.IdentityNumber;
        var walletNo = string.IsNullOrWhiteSpace(req.WalletNumber) ? crew.WalletNumber : req.WalletNumber;

        if (string.IsNullOrWhiteSpace(identityNo) || string.IsNullOrWhiteSpace(walletNo))
            return BadRequest("TCKN ve Cüzdan Numarası zorunludur.");

        var rawJson = await _uabService.VerifyWalletRawAsync(identityNo, walletNo, ct);

        // Güncel değerleri Crew üzerine yazıp kaydet
        crew.IdentityNumber = identityNo.Trim();
        crew.WalletNumber = walletNo.Trim();
        os.CommitChanges();

        var result = UabDocumentMapper.SyncCrewAndDocuments(
            os,
            rawJson,
            identityNo,
            walletNo);

        // Fotoğrafı UAB'den indirip Crew'in Google Drive klasörüne kaydet (mükerrer yüklemeyi önle)
        bool photoUploaded = false;
        string? photoUrl = null;
        string? photoError = null;

        var photoFile = ExtractPhotoFileName(rawJson);
        if (!string.IsNullOrWhiteSpace(photoFile))
        {
            var sourceUrl = photoFile.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? photoFile
                : $"https://gemiadami.uab.gov.tr/api/files/{photoFile}";

            photoUrl = sourceUrl;

            try
            {
                using var docOs = _objectSpaceFactory.CreateObjectSpace(typeof(ManagedDocument));
                var existingPhoto = docOs.GetObjectsQuery<ManagedDocument>()
                    .FirstOrDefault(d =>
                        d.OwnerEntityName == "Crew" &&
                        d.OwnerOid == crew.Oid &&
                        d.DocumentType == "CREW_PHOTO" &&
                        !d.IsArchived &&
                        d.OriginalFileName == photoFile);

                if (existingPhoto != null)
                {
                    if (!string.IsNullOrWhiteSpace(existingPhoto.DriveFileUrl))
                        photoUrl = existingPhoto.DriveFileUrl;
                }
                else
                {
                    using var httpClient = new HttpClient();
                    var photoBytes = await httpClient.GetByteArrayAsync(sourceUrl, ct);

                    if (photoBytes.Length > 0)
                    {
                        var ext = Path.GetExtension(photoFile);
                        if (string.IsNullOrWhiteSpace(ext)) ext = ".png";

                        using var ms = new MemoryStream(photoBytes);
                        var formFile = new FormFile(ms, 0, photoBytes.Length, "file", photoFile)
                        {
                            Headers = new HeaderDictionary(),
                            ContentType = ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                                          ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
                                ? "image/jpeg"
                                : "image/png"
                        };

                        var photoDoc = await _uploadService.UploadForOwnerAsync(
                            ownerEntity: crew,
                            file: formFile,
                            documentType: "CREW_PHOTO",
                            ruleKey: "Default",
                            subFolderPath: null,
                            customFileName: $"{crew.Oid}_photo{ext}",
                            issueDate: DateTime.UtcNow,
                            expiryDate: null,
                            makePublicThumbnail: true,
                            ct: ct);

                        photoUploaded = true;
                        if (!string.IsNullOrWhiteSpace(photoDoc.DriveFileUrl))
                            photoUrl = photoDoc.DriveFileUrl;
                    }
                }

                // Crew üzerinde PhotoUrl property'si varsa güncelle
                TrySetProperty(crew, "PhotoUrl", photoUrl);
                os.CommitChanges();
            }
            catch (Exception ex)
            {
                photoError = ex.Message;
            }
        }

        return Ok(new
        {
            success = true,
            crewOid = result.CrewOid,
            walletNumber = crew.WalletNumber,
            walletStatus = crew.WalletStatus,
            addedDocumentsCount = result.AddedCount,
            updatedDocumentsCount = result.UpdatedCount,
            totalDocuments = result.TotalDocuments,
            photoUploaded,
            photoUrl,
            photoError
        });
    }

    private static string? ExtractPhotoFileName(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        if (doc.RootElement.TryGetProperty("value", out var value) &&
            value.TryGetProperty("photo", out var photo) &&
            photo.ValueKind == JsonValueKind.String)
        {
            return photo.GetString()?.Trim();
        }
        return null;
    }

    private static void TrySetProperty(object target, string propName, object? val)
    {
        if (val == null) return;
        var pi = target.GetType().GetProperty(propName);
        if (pi != null && pi.CanWrite && pi.PropertyType.IsAssignableFrom(val.GetType()))
        {
            pi.SetValue(target, val);
        }
    }

    public record UabVerifyRequest(string IdentityNumber, string WalletNumber);
}