using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Modules.ENDORSEMENT.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace FarosAPI.WebApi.Modules.ENDORSEMENT.Controllers
{
    [ApiController]
    [Route("api/endorsements")]
    [Authorize]
    public class EndorsementRequirementsController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;
        private readonly IWebHostEnvironment _env;

        public EndorsementRequirementsController(
            IObjectSpaceFactory objectSpaceFactory,
            IWebHostEnvironment env)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _env = env;
        }

        // 1. Personelin aktif ManagedDocument kayıtları ile EndorsementRequirement.RequiredDocCodesCsv eşleştirmesi
        [HttpPost("{id:guid}/check-requirements")]
        public IActionResult CheckRequirements(Guid id)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(Endorsement));
            var endorsement = os.GetObjectByKey<Endorsement>(id);
            if (endorsement == null)
                return NotFound("Endorsement kaydı bulunamadı.");

            var flagCode = string.IsNullOrWhiteSpace(endorsement.FlagCode)
                ? "GEN"
                : endorsement.FlagCode.Trim().ToUpperInvariant();

            var code = endorsement.EndorsementTypeCode?.Trim().ToUpperInvariant() ?? "";

            // Önce bayrağa özel kuralı bul; yoksa GEN fallback
            var req = os.GetObjectsQuery<EndorsementRequirement>()
                .FirstOrDefault(r => r.FlagCode == flagCode && r.Code == code)
                ?? os.GetObjectsQuery<EndorsementRequirement>()
                    .FirstOrDefault(r => r.FlagCode == "GEN" && r.Code == code);

            if (req == null)
            {
                return Ok(new
                {
                    endorsementOid = endorsement.Oid,
                    flagCode,
                    code,
                    hasRequirement = false,
                    allMatched = false,
                    requiresVerification = false,
                    verificationMethod = "NONE",
                    verificationTarget = (string)null,
                    applicationFormCode = (string)null,
                    items = Array.Empty<object>()
                });
            }

            var requiredCodes = (req.RequiredDocCodesCsv ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim().ToUpperInvariant())
                .Distinct()
                .ToList();

            var docs = os.GetObjectsQuery<ManagedDocument>()
                .Where(d => d.OwnerEntityName == "Crew" &&
                            d.OwnerOid == endorsement.CrewOid &&
                            !d.IsArchived)
                .ToList();

            var today = DateTime.UtcNow.Date;
            var items = new List<object>();
            bool allMatched = true;
            int matchedCount = 0;

            foreach (var docCode in requiredCodes)
            {
                var candidate = docs
                    .Where(d => string.Equals(d.DocumentType?.Trim(), docCode, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(d => d.ExpiryDate ?? DateTime.MaxValue)
                    .FirstOrDefault();

                bool matched = false;
                string reason = "Missing";

                if (candidate != null)
                {
                    if (!candidate.ExpiryDate.HasValue || candidate.ExpiryDate.Value.Date >= today)
                    {
                        matched = true;
                        reason = "Valid";
                        matchedCount++;
                    }
                    else
                    {
                        reason = "Expired";
                    }
                }

                if (!matched)
                    allMatched = false;

                items.Add(new
                {
                    docTypeCode = docCode,
                    matched,
                    reason,
                    matchedDocumentOid = candidate?.Oid,
                    documentNumber = candidate?.DocumentNumber,
                    expiryDate = candidate?.ExpiryDate,
                    driveFileUrl = candidate?.DriveFileUrl
                });
            }

            return Ok(new
            {
                endorsementOid = endorsement.Oid,
                flagCode,
                code,
                hasRequirement = true,
                allMatched,
                totalRequirements = items.Count,
                matchedCount,
                requiresVerification = req.RequiresVerification,
                verificationMethod = string.IsNullOrWhiteSpace(req.VerificationMethod) ? "NONE" : req.VerificationMethod,
                verificationTarget = req.VerificationTarget,
                applicationFormCode = req.ApplicationFormCode,
                stcwRule = req.StcwRule,
                items
            });
        }

        // 2. Sabit Endorsement İsimleri (endorsement-types-presets.json) -> EndorsementType
        [HttpPost("types/sync-presets")]
        public IActionResult SyncTypePresets()
        {
            var path = Path.Combine(_env.ContentRootPath, "Config", "endorsement-types-presets.json");
            if (!System.IO.File.Exists(path))
                return NotFound($"Preset dosyası bulunamadı: {path}");

            var json = System.IO.File.ReadAllText(path);
            var wrapper = JsonSerializer.Deserialize<EndorsementTypePresetFile>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (wrapper?.Items == null || wrapper.Items.Count == 0)
                return BadRequest("Preset dosyası boş veya geçersiz.");

            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(EndorsementType));
            var existing = os.GetObjectsQuery<EndorsementType>().ToList();

            int createdCount = 0;
            int updatedCount = 0;

            foreach (var p in wrapper.Items)
            {
                var code = p.Code?.Trim().ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(code)) continue;

                var entity = existing.FirstOrDefault(x =>
                    string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));

                if (entity == null)
                {
                    entity = os.CreateObject<EndorsementType>();
                    entity.Code = code;
                    createdCount++;
                }
                else
                {
                    updatedCount++;
                }

                entity.Name = p.Name;
                entity.StcwRule = p.StcwRule;
                entity.BaseDocument = p.BaseDocument;
            }

            os.CommitChanges();

            return Ok(new { success = true, createdCount, updatedCount, totalPresets = wrapper.Items.Count });
        }

        // 3. Bayrak Gereklilikleri (endorsement-requirement-presets.json) -> EndorsementRequirement
        [HttpPost("requirements/sync-presets")]
        public IActionResult SyncRequirementPresets()
        {
            var path = Path.Combine(_env.ContentRootPath, "Config", "endorsement-requirement-presets.json");
            if (!System.IO.File.Exists(path))
                return NotFound($"Preset dosyası bulunamadı: {path}");

            var json = System.IO.File.ReadAllText(path);
            var wrapper = JsonSerializer.Deserialize<EndorsementRequirementPresetFile>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (wrapper?.Items == null || wrapper.Items.Count == 0)
                return BadRequest("Preset dosyası boş veya geçersiz.");

            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(EndorsementRequirement));
            var existing = os.GetObjectsQuery<EndorsementRequirement>().ToList();

            int createdCount = 0;
            int updatedCount = 0;

            foreach (var p in wrapper.Items)
            {
                var flag = string.IsNullOrWhiteSpace(p.FlagCode) ? "GEN" : p.FlagCode.Trim().ToUpperInvariant();
                var code = p.Code?.Trim().ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(code)) continue;

                var entity = existing.FirstOrDefault(x =>
                    string.Equals(x.FlagCode, flag, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));

                if (entity == null)
                {
                    entity = os.CreateObject<EndorsementRequirement>();
                    entity.FlagCode = flag;
                    entity.Code = code;
                    createdCount++;
                }
                else
                {
                    updatedCount++;
                }

                entity.Name = p.Name;
                entity.StcwRule = p.StcwRule;
                entity.RequiredDocCodesCsv = p.RequiredDocCodesCsv;
                entity.RequiresVerification = p.RequiresVerification;
                entity.VerificationMethod = string.IsNullOrWhiteSpace(p.VerificationMethod)
                    ? "NONE"
                    : p.VerificationMethod.Trim().ToUpperInvariant();
                entity.VerificationTarget = p.VerificationTarget;
                entity.ApplicationFormCode = p.ApplicationFormCode;
                entity.Notes = p.Notes;
            }

            os.CommitChanges();

            return Ok(new { success = true, createdCount, updatedCount, totalPresets = wrapper.Items.Count });
        }
    }

    public class EndorsementTypePresetFile
    {
        public int Version { get; set; }
        public List<EndorsementTypePresetDto> Items { get; set; } = new();
    }

    public class EndorsementTypePresetDto
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public string StcwRule { get; set; }
        public string BaseDocument { get; set; }
    }

    public class EndorsementRequirementPresetFile
    {
        public int Version { get; set; }
        public List<EndorsementRequirementPresetDto> Items { get; set; } = new();
    }

    public class EndorsementRequirementPresetDto
    {
        public string FlagCode { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public string StcwRule { get; set; }
        public string RequiredDocCodesCsv { get; set; }
        public bool RequiresVerification { get; set; }
        public string VerificationMethod { get; set; } = "NONE";
        public string VerificationTarget { get; set; }
        public string ApplicationFormCode { get; set; }
        public string Notes { get; set; }
    }
}