using System;
using System.Collections.Generic;
using System.Linq;
using DevExpress.Data.Filtering;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.Modules.CERTIFICATES.Entities;
using FarosAPI.WebApi.Modules.CERTIFICATES.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FarosAPI.WebApi.Modules.CERTIFICATES.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/certificates")]
    public class CertificatesController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;

        public CertificatesController(IObjectSpaceFactory objectSpaceFactory)
        {
            _objectSpaceFactory = objectSpaceFactory;
        }

        // 1. Yeni sertifika oluştur + otomatik lifecycle & sörvey pencerelerini hesapla
        [HttpPost]
        public IActionResult Create([FromBody] CreateShipCertificateRequest req)
        {
            if (req.ShipOid == Guid.Empty)
                return BadRequest(new { message = "ShipOid zorunludur." });

            if (req.CertificateTypeOid == Guid.Empty)
                return BadRequest(new { message = "CertificateTypeOid zorunludur." });

            using var os = _objectSpaceFactory.CreateObjectSpace<ShipCertificate>();

            var certType = os.GetObjectByKey<CertificateType>(req.CertificateTypeOid);
            if (certType == null)
                return NotFound(new { message = "CertificateType bulunamadı." });

            var cert = os.CreateObject<ShipCertificate>();
            cert.ShipOid = req.ShipOid;
            cert.CertificateType = certType;
            cert.CertificateNo = req.CertificateNo?.Trim();
            cert.FlagCode = req.FlagCode?.Trim().ToUpperInvariant();
            cert.IssuingAuthority = req.IssuingAuthority?.Trim();
            cert.IssueType = req.IssueType;
            cert.IssueDate = req.IssueDate;
            cert.ExpiryDate = req.ExpiryDate;
            cert.CycleReferenceDate = req.CycleReferenceDate ?? req.IssueDate;
            cert.AnniversaryDate = req.AnniversaryDate ?? cert.ExpiryDate;
            cert.IsPermanent = req.IsPermanent || certType.PatternType == CertificatePatternType.Permanent;
            cert.Notes = req.Notes;

            // Expiry girilmediyse ve süresiz değilse CertificateType.ValidityMonths kadar ekle
            if (!cert.IsPermanent && !cert.ExpiryDate.HasValue && cert.IssueDate.HasValue && certType.ValidityMonths > 0)
            {
                cert.ExpiryDate = cert.IssueDate.Value.AddMonths(certType.ValidityMonths);
            }

            cert.RecalculateLifecycle(certType.DefaultExpiringSoonDays);

            os.CommitChanges();

            return Ok(MapResponse(cert));
        }

        // 2. Tekil sertifika + tüm pencereleri getir
        [HttpGet("{oid:guid}")]
        public IActionResult GetById(Guid oid)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<ShipCertificate>();
            var cert = os.GetObjectByKey<ShipCertificate>(oid);
            if (cert == null)
                return NotFound(new { message = "ShipCertificate bulunamadı." });

            return Ok(MapResponse(cert));
        }

        // 3. Tarih/tip güncelle + lifecycle yeniden hesapla
        [HttpPut("{oid:guid}")]
        public IActionResult Update(Guid oid, [FromBody] UpdateShipCertificateRequest req)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<ShipCertificate>();
            var cert = os.GetObjectByKey<ShipCertificate>(oid);
            if (cert == null)
                return NotFound(new { message = "ShipCertificate bulunamadı." });

            if (req.CertificateNo != null) cert.CertificateNo = req.CertificateNo.Trim();
            if (req.FlagCode != null) cert.FlagCode = req.FlagCode.Trim().ToUpperInvariant();
            if (req.IssuingAuthority != null) cert.IssuingAuthority = req.IssuingAuthority.Trim();
            if (req.IssueType.HasValue) cert.IssueType = req.IssueType.Value;
            if (req.IssueDate.HasValue) cert.IssueDate = req.IssueDate;
            if (req.ExpiryDate.HasValue) cert.ExpiryDate = req.ExpiryDate;
            if (req.CycleReferenceDate.HasValue) cert.CycleReferenceDate = req.CycleReferenceDate;
            if (req.AnniversaryDate.HasValue) cert.AnniversaryDate = req.AnniversaryDate;
            if (req.IsPermanent.HasValue) cert.IsPermanent = req.IsPermanent.Value;
            if (req.Notes != null) cert.Notes = req.Notes;

            var warnDays = cert.CertificateType?.DefaultExpiringSoonDays ?? 60;
            cert.RecalculateLifecycle(warnDays);

            os.CommitChanges();

            return Ok(MapResponse(cert));
        }

        // 4. Tek bir sertifikanın lifecycle durumunu elle yeniden hesapla
        [HttpPost("{oid:guid}/recalculate")]
        public IActionResult Recalculate(Guid oid)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<ShipCertificate>();
            var cert = os.GetObjectByKey<ShipCertificate>(oid);
            if (cert == null)
                return NotFound(new { message = "ShipCertificate bulunamadı." });

            var warnDays = cert.CertificateType?.DefaultExpiringSoonDays ?? 60;
            cert.RecalculateLifecycle(warnDays);
            os.CommitChanges();

            return Ok(MapResponse(cert));
        }

        // 5. Sörvey / Audit penceresi kapat (Endorsement & Renewal 3 Ay Kuralı dahil)
        [HttpPost("{certOid:guid}/windows/{windowOid:guid}/complete")]
        public IActionResult CompleteWindow(
            Guid certOid,
            Guid windowOid,
            [FromBody] CompleteSurveyWindowRequest req)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<ShipCertificate>();
            var cert = os.GetObjectByKey<ShipCertificate>(certOid);
            if (cert == null)
                return NotFound(new { message = "ShipCertificate bulunamadı." });

            var window = cert.SurveyWindows.FirstOrDefault(w => w.Oid == windowOid);
            if (window == null)
                return NotFound(new { message = "SurveyWindow bulunamadı." });

            var completedDate = (req.CompletedDate ?? DateTime.Today).Date;
            window.CompletedDate = completedDate;
            window.State = SurveyWindowState.Completed;
            window.EndorsementRefNo = req.EndorsementRefNo?.Trim();
            if (!string.IsNullOrWhiteSpace(req.Note))
                window.Note = req.Note.Trim();

            DateTime? newCycleStart = null;
            DateTime? newExpiryDate = null;

            // SOLAS Reg. I/14 Renewal 3 Ay Kuralı
            if (window.WindowType == SurveyWindowType.Renewal && req.StartNewCycle)
            {
                newCycleStart = CertificateLifecycleEngine.CalculateNewCycleStartAfterRenewal(cert, completedDate);
                var validityMonths = cert.CertificateType?.ValidityMonths ?? 60;
                newExpiryDate = newCycleStart.Value.AddMonths(validityMonths);

                cert.CycleReferenceDate = newCycleStart;
                cert.AnniversaryDate = newExpiryDate;
                cert.ExpiryDate = newExpiryDate;
                cert.IssueDate = completedDate;
                cert.IssueType = CertificateIssueType.FullTerm;
            }

            var warnDays = cert.CertificateType?.DefaultExpiringSoonDays ?? 60;
            cert.RecalculateLifecycle(warnDays);

            os.CommitChanges();

            return Ok(new
            {
                success = true,
                completedWindow = window.WindowType.ToString(),
                completedDate,
                newCycleStart,
                newExpiryDate,
                certificate = MapResponse(cert)
            });
        }

        // 6. Gemi için uygun tüm CertificateType kayıtlarından taslak sertifika seti aç
        [HttpPost("generate-for-ship/{shipOid:guid}")]
        public IActionResult GenerateForShip(Guid shipOid, [FromBody] GenerateForShipRequest req)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<ShipCertificate>();

            var allTypes = os.GetObjectsQuery<CertificateType>()
                .Where(t => t.IsActive)
                .ToList();

            var existingTypeOids = os.GetObjectsQuery<ShipCertificate>()
                .Where(c => c.ShipOid == shipOid && c.CertificateType != null)
                .Select(c => c.CertificateType.Oid)
                .ToHashSet();

            int created = 0;
            int skipped = 0;

            foreach (var ct in allTypes)
            {
                if (existingTypeOids.Contains(ct.Oid))
                {
                    skipped++;
                    continue;
                }

                // GT filtresi
                if (req.GrossTonnage.HasValue)
                {
                    if (ct.MinGrossTonnage.HasValue && req.GrossTonnage.Value < ct.MinGrossTonnage.Value)
                        continue;
                    if (ct.MaxGrossTonnage.HasValue && req.GrossTonnage.Value > ct.MaxGrossTonnage.Value)
                        continue;
                }

                // İnşa yılı filtresi
                if (req.BuildYear.HasValue && ct.MinBuildYear.HasValue && req.BuildYear.Value < ct.MinBuildYear.Value)
                    continue;

                // Gemi tipi filtresi (boşsa tümüne uygulanır)
                if (!string.IsNullOrWhiteSpace(req.ShipTypeCode) && !string.IsNullOrWhiteSpace(ct.ApplicableShipTypeCodes))
                {
                    var allowed = ct.ApplicableShipTypeCodes
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                    if (!allowed.Any(a => a.Equals(req.ShipTypeCode.Trim(), StringComparison.OrdinalIgnoreCase)))
                        continue;
                }

                var cert = os.CreateObject<ShipCertificate>();
                cert.ShipOid = shipOid;
                cert.CertificateType = ct;
                cert.FlagCode = req.FlagCode?.Trim().ToUpperInvariant();
                cert.IsPermanent = ct.PatternType == CertificatePatternType.Permanent;
                cert.Status = cert.IsPermanent ? CertificateLifecycleStatus.Valid : CertificateLifecycleStatus.Draft;

                created++;
            }

            if (created > 0)
                os.CommitChanges();

            return Ok(new { success = true, shipOid, created, skipped });
        }

        // 7. Tüm aktif sertifikaların günlük durum kontrolünü çalıştır
        [HttpPost("refresh-all-statuses")]
        public IActionResult RefreshAllStatuses()
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<ShipCertificate>();
            var certs = os.GetObjectsQuery<ShipCertificate>()
                .Where(c => c.Status != CertificateLifecycleStatus.Cancelled)
                .ToList();

            foreach (var cert in certs)
            {
                var warnDays = cert.CertificateType?.DefaultExpiringSoonDays ?? 60;
                cert.RecalculateLifecycle(warnDays);
            }

            os.CommitChanges();

            return Ok(new { success = true, refreshedCount = certs.Count });
        }

        private static object MapResponse(ShipCertificate c) => new
        {
            oid = c.Oid,
            refCode = c.RefCode,
            shipOid = c.ShipOid,
            certificateTypeCode = c.CertificateType?.Code,
            certificateTypeName = c.CertificateType?.Name,
            patternType = c.CertificateType?.PatternType.ToString(),
            certificateNo = c.CertificateNo,
            flagCode = c.FlagCode,
            issuingAuthority = c.IssuingAuthority,
            issueType = c.IssueType.ToString(),
            issueDate = c.IssueDate,
            expiryDate = c.ExpiryDate,
            cycleReferenceDate = c.CycleReferenceDate,
            anniversaryDate = c.AnniversaryDate,
            isPermanent = c.IsPermanent,
            status = c.Status.ToString(),
            activeDocumentOid = c.ActiveDocumentOid,
            lastWorkOrderOid = c.LastWorkOrderOid,
            notes = c.Notes,
            surveyWindows = c.SurveyWindows
                .OrderBy(w => w.StepIndex)
                .Select(w => new
                {
                    oid = w.Oid,
                    windowType = w.WindowType.ToString(),
                    stepIndex = w.StepIndex,
                    dueDate = w.DueDate,
                    windowStart = w.WindowStart,
                    windowEnd = w.WindowEnd,
                    completedDate = w.CompletedDate,
                    state = w.State.ToString(),
                    isMandatory = w.IsMandatory,
                    endorsementRefNo = w.EndorsementRefNo,
                    note = w.Note
                }).ToList()
        };
    }

    public class CreateShipCertificateRequest
    {
        public Guid ShipOid { get; set; }
        public Guid CertificateTypeOid { get; set; }
        public string CertificateNo { get; set; }
        public string FlagCode { get; set; }
        public string IssuingAuthority { get; set; }
        public CertificateIssueType IssueType { get; set; } = CertificateIssueType.FullTerm;
        public DateTime? IssueDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public DateTime? CycleReferenceDate { get; set; }
        public DateTime? AnniversaryDate { get; set; }
        public bool IsPermanent { get; set; }
        public string Notes { get; set; }
    }

    public class UpdateShipCertificateRequest
    {
        public string CertificateNo { get; set; }
        public string FlagCode { get; set; }
        public string IssuingAuthority { get; set; }
        public CertificateIssueType? IssueType { get; set; }
        public DateTime? IssueDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public DateTime? CycleReferenceDate { get; set; }
        public DateTime? AnniversaryDate { get; set; }
        public bool? IsPermanent { get; set; }
        public string Notes { get; set; }
    }

    public class CompleteSurveyWindowRequest
    {
        public DateTime? CompletedDate { get; set; }
        public string EndorsementRefNo { get; set; }
        public string Note { get; set; }
        public bool StartNewCycle { get; set; } = true;
    }

    public class GenerateForShipRequest
    {
        public string FlagCode { get; set; }
        public string ShipTypeCode { get; set; }
        public int? GrossTonnage { get; set; }
        public int? BuildYear { get; set; }
    }
}