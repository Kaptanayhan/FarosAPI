using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.Modules.CREW.Entities;
using FarosAPI.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FarosAPI.WebApi.Controllers;

[ApiController]
[Route("api/crew")]
[Authorize]
public class CrewSyncController : ControllerBase
{
    private readonly IObjectSpaceFactory _objectSpaceFactory;
    private readonly UabVerificationService _uabService;

    public CrewSyncController(
        IObjectSpaceFactory objectSpaceFactory,
        UabVerificationService uabService)
    {
        _objectSpaceFactory = objectSpaceFactory;
        _uabService = uabService;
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

    // 2. Kayıtlı Crew için UAB'den çek + Crew güncelle + tüm STCW sertifikalarını ManagedDocument'a kaydet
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

        return Ok(new
        {
            success = true,
            crewOid = result.CrewOid,
            walletNumber = crew.WalletNumber,
            walletStatus = crew.WalletStatus,
            addedDocumentsCount = result.AddedCount,
            updatedDocumentsCount = result.UpdatedCount,
            totalDocuments = result.TotalDocuments
        });
    }

    public record UabVerifyRequest(string IdentityNumber, string WalletNumber);
}