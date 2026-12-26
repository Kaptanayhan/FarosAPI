using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using DevExpress.Data.Filtering;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.Modules.CERTIFICATES.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace FarosAPI.WebApi.Modules.CERTIFICATES.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/certificates")]
    public class CertificateSeedController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;
        private readonly IWebHostEnvironment _env;

        public CertificateSeedController(IObjectSpaceFactory objectSpaceFactory, IWebHostEnvironment env)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _env = env;
        }

        [HttpPost("seed-types")]
        public IActionResult SeedCertificateTypes()
        {
            var filePath = Path.Combine(_env.ContentRootPath, "Config", "certificate-type-presets.json");
            if (!System.IO.File.Exists(filePath))
                return NotFound(new { message = "Config/certificate-type-presets.json bulunamadı." });

            var json = System.IO.File.ReadAllText(filePath);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var preset = JsonSerializer.Deserialize<CertTypePresetFile>(json, options);

            if (preset?.Items == null || preset.Items.Count == 0)
                return BadRequest(new { message = "Preset dosyasında yüklenecek kayıt yok." });

            using var os = _objectSpaceFactory.CreateObjectSpace<CertificateType>();

            int added = 0;
            int skipped = 0;

            foreach (var row in preset.Items)
            {
                if (string.IsNullOrWhiteSpace(row.Code)) continue;

                var exists = os.FindObject<CertificateType>(
                    CriteriaOperator.Parse("Code = ?", row.Code.Trim()));

                if (exists != null)
                {
                    skipped++;
                    continue;
                }

                var ct = os.CreateObject<CertificateType>();
                ct.Code = row.Code.Trim();
                ct.Name = row.Name?.Trim();
                ct.Category = Enum.TryParse<CertificateCategory>(row.Category, true, out var cat)
                    ? cat : CertificateCategory.Statutory;
                ct.PatternType = Enum.TryParse<CertificatePatternType>(row.PatternType, true, out var pat)
                    ? pat : CertificatePatternType.Hssc5Year;
                ct.ValidityMonths = row.ValidityMonths;
                ct.DefaultWindowMonthsBefore = row.DefaultWindowMonthsBefore ?? 3;
                ct.DefaultWindowMonthsAfter = row.DefaultWindowMonthsAfter ?? 3;
                ct.DefaultExpiringSoonDays = row.DefaultExpiringSoonDays ?? 60;
                ct.IsStatutory = row.IsStatutory ?? true;
                ct.RequiresSurvey = row.RequiresSurvey ?? false;
                ct.RequiresAudit = row.RequiresAudit ?? false;
                ct.AllowExtension = row.AllowExtension ?? false;
                ct.MaxSingleExtensionDays = row.MaxSingleExtensionDays ?? 90;
                ct.MaxTotalExtensionDays = row.MaxTotalExtensionDays ?? 90;
                ct.MaxExtensionCount = row.MaxExtensionCount ?? 1;
                ct.ApplicableShipTypeCodes = row.ApplicableShipTypeCodes;
                ct.MinGrossTonnage = row.MinGrossTonnage;
                ct.MaxGrossTonnage = row.MaxGrossTonnage;
                ct.MinBuildYear = row.MinBuildYear;
                ct.RegulationReference = row.RegulationReference;
                ct.BaseInfo = row.BaseInfo;
                ct.IsActive = true;

                added++;
            }

            if (added > 0)
                os.CommitChanges();

            return Ok(new
            {
                success = true,
                version = preset.Version,
                added,
                skipped,
                totalInPreset = preset.Items.Count
            });
        }

        private class CertTypePresetFile
        {
            public int Version { get; set; }
            public List<CertTypePresetItem> Items { get; set; } = new();
        }

        private class CertTypePresetItem
        {
            public string Code { get; set; }
            public string Name { get; set; }
            public string Category { get; set; }
            public string PatternType { get; set; }
            public int ValidityMonths { get; set; }
            public int? DefaultWindowMonthsBefore { get; set; }
            public int? DefaultWindowMonthsAfter { get; set; }
            public int? DefaultExpiringSoonDays { get; set; }
            public bool? IsStatutory { get; set; }
            public bool? RequiresSurvey { get; set; }
            public bool? RequiresAudit { get; set; }
            public bool? AllowExtension { get; set; }
            public int? MaxSingleExtensionDays { get; set; }
            public int? MaxTotalExtensionDays { get; set; }
            public int? MaxExtensionCount { get; set; }
            public string ApplicableShipTypeCodes { get; set; }
            public int? MinGrossTonnage { get; set; }
            public int? MaxGrossTonnage { get; set; }
            public int? MinBuildYear { get; set; }
            public string RegulationReference { get; set; }
            public string BaseInfo { get; set; }
        }
    }
}