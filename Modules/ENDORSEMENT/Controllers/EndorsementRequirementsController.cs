using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Modules.ENDORSEMENT.Entities;
using FarosAPI.WebApi.Modules.ENDORSEMENT.Services;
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

        // 1. Alias (yazım farkı) haritası — emniyet kemeri olarak
        private static readonly Dictionary<string, string[]> DocAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["SEAMANS_BOOK"] = new[] { "SEAMAN_BOOK", "SEAMANS_BOOK", "CDC" },
            ["SEAMAN_BOOK"] = new[] { "SEAMAN_BOOK", "SEAMANS_BOOK", "CDC" },
            ["MEDICAL_CERT"] = new[] { "MEDICAL_CERT", "MEDICAL", "MEDICAL_FITNESS" },
            ["COP_AB_DECK"] = new[] { "COP_AB_DECK", "AB_DECK" },
            ["COP_AB_ENGINE"] = new[] { "COP_AB_ENGINE", "AB_ENGINE" },
            ["COP_RFPNW"] = new[] { "COP_RFPNW", "RFPNW" },
            ["COP_RFPEW"] = new[] { "COP_RFPEW", "RFPEW" },
        };

        // 2. STCW / İngilizce isim ipuçları (eski genel COC / STCW kayıtları için fallback)
        private static readonly Dictionary<string, string[]> StcwHints = new(StringComparer.OrdinalIgnoreCase)
        {
            ["COP_AB_DECK"] = new[] { "II/5", "ABLE SEAFARER DECK" },
            ["AB_DECK"] = new[] { "II/5", "ABLE SEAFARER DECK" },
            ["COP_AB_ENGINE"] = new[] { "III/5", "ABLE SEAFARER ENGINE" },
            ["COP_RFPNW"] = new[] { "II/4", "NAVIGATIONAL WATCHKEEPING" },
            ["COP_RFPEW"] = new[] { "III/4", "ENGINEERING WATCH" },
            ["SSO"] = new[] { "VI/5", "SHIP SECURITY OFFICER" },
            ["DSD"] = new[] { "VI/6, PAR. 4", "VI/6, PAR. 6", "DESIGNATED SECURITY DUTIES" },
            ["PSA"] = new[] { "VI/6, PAR. 1", "SECURITY AWARENESS" },
            ["BST"] = new[] { "VI/1", "ELEMENTARY FIRST AID", "FIRE PREVENTION", "PERSONAL SAFETY", "PERSONAL SURVIVAL" },
            ["PSCRB"] = new[] { "VI/2", "SURVIVAL CRAFT" },
            ["AFF"] = new[] { "VI/3", "ADVANCED FIRE FIGHTING" },
            ["MFA"] = new[] { "VI/4, PAR. 1", "MEDICAL FIRST AID" },
            ["MECA"] = new[] { "VI/4, PAR. 2", "MEDICAL CARE" },
            ["COOK_CERT"] = new[] { "3.2", "COOK" },
            ["TANKER_BT_OC"] = new[] { "V/1-1", "BASIC TRAINING FOR OIL AND CHEMICAL" },
            ["TANKER_AT_OIL"] = new[] { "V/1-1", "ADVANCED TRAINING FOR OIL" },
            ["TANKER_AT_CHEM"] = new[] { "V/1-1", "ADVANCED TRAINING FOR CHEMICAL" },
        };

        public EndorsementRequirementsController(
            IObjectSpaceFactory objectSpaceFactory,
            IWebHostEnvironment env)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _env = env;
        }

        // 1. Personelin aktif ManagedDocument kayıtları ile EndorsementRequirement.RequiredDocCodesCsv eşleştirmesi
        //    ve sonucu EndorsementChecklistItem tablosuna kalıcı olarak kaydetme (upsert)
        [HttpPost("{id:guid}/check-requirements")]
        public IActionResult CheckRequirements(Guid id)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(Endorsement));
            var endorsement = os.GetObjectByKey<Endorsement>(id);
            if (endorsement == null)
                return NotFound("Endorsement kaydı bulunamadı.");

            if (endorsement.Application == null)
                return BadRequest("Endorsement bir EndorsementApplication kaydına bağlı değil.");

            var flagCode = string.IsNullOrWhiteSpace(endorsement.Application.FlagCode)
                ? "GEN"
                : endorsement.Application.FlagCode.Trim().ToUpperInvariant();

            var crewOid = endorsement.Application.CrewOid;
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
                    totalRequirements = 0,
                    matchedCount = 0,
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
                            d.OwnerOid == crewOid &&
                            !d.IsArchived)
                .ToList();

            var existingChecklist = os.GetObjectsQuery<EndorsementChecklistItem>()
                .Where(x => x.EndorsementOid == endorsement.Oid)
                .ToList();

            var today = DateTime.UtcNow.Date;
            var items = new List<object>();
            bool allMatched = true;
            int matchedCount = 0;
            int sortOrder = 1;

            foreach (var docCode in requiredCodes)
            {
                var candidate = FindBestDocument(docs, docCode);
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

                var row = existingChecklist.FirstOrDefault(x =>
                    !x.IsManual &&
                    string.Equals(x.DocTypeCode, docCode, StringComparison.OrdinalIgnoreCase));

                if (row == null)
                {
                    row = os.CreateObject<EndorsementChecklistItem>();
                    row.EndorsementOid = endorsement.Oid;
                    row.DocTypeCode = docCode;
                    row.IsManual = false;
                    existingChecklist.Add(row);
                }

                row.DisplayName = candidate?.OriginalFileName ?? docCode;
                row.Matched = matched;
                row.Reason = reason;
                row.MatchedDocumentOid = candidate?.Oid;
                row.DocumentNumber = candidate?.DocumentNumber;
                row.ExpiryDate = candidate?.ExpiryDate;
                row.DriveFileUrl = candidate?.DriveFileUrl;
                row.SortOrder = sortOrder++;

                items.Add(new
                {
                    oid = row.Oid,
                    docTypeCode = row.DocTypeCode,
                    displayName = row.DisplayName,
                    matched = row.Matched,
                    reason = row.Reason,
                    matchedDocumentOid = row.MatchedDocumentOid,
                    documentNumber = row.DocumentNumber,
                    expiryDate = row.ExpiryDate,
                    driveFileUrl = row.DriveFileUrl,
                    isManual = row.IsManual,
                    sortOrder = row.SortOrder
                });
            }

            // Engine: Stepper / Status otomatik güncellemesi (ileri aşamadakileri geri çekmez)
            EndorsementLifecycleEngine.OnRequirementsChecked(endorsement, allMatched, items.Count);

            os.CommitChanges();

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

        private static ManagedDocument FindBestDocument(List<ManagedDocument> docs, string docCode)
        {
            // A) Birebir DocumentType veya Alias eşleşmesi
            var acceptedTypes = DocAliases.TryGetValue(docCode, out var aliases)
                ? aliases
                : new[] { docCode };

            var exact = docs
                .Where(d => acceptedTypes.Any(a =>
                    string.Equals(d.DocumentType?.Trim(), a, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(d => d.ExpiryDate ?? DateTime.MaxValue)
                .FirstOrDefault();

            if (exact != null) return exact;

            // B) UAB'den genel COC / STCW geldiyse STCW kuralı veya İngilizce isimle yakala
            if (StcwHints.TryGetValue(docCode, out var hints))
            {
                var byStcw = docs
                    .Where(d =>
                    {
                        var desc = d.Description ?? "";
                        var name = d.OriginalFileName ?? "";
                        return hints.Any(h =>
                            desc.Contains(h, StringComparison.OrdinalIgnoreCase) ||
                            name.Contains(h, StringComparison.OrdinalIgnoreCase));
                    })
                    .OrderByDescending(d => d.ExpiryDate ?? DateTime.MaxValue)
                    .FirstOrDefault();

                if (byStcw != null) return byStcw;
            }

            return null;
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