using System;
using System.Linq;
using FarosAPI.WebApi.Modules.CERTIFICATES.Entities;

namespace FarosAPI.WebApi.Modules.CERTIFICATES.Services
{
    public static class CertificateLifecycleEngine
    {
        public static void Recalculate(ShipCertificate cert, int expiringSoonDays = 30)
        {
            if (cert == null) return;

            SyncSurveyWindows(cert);
            EvaluateWindowStates(cert);
            EvaluateStatus(cert, expiringSoonDays);
        }

        private static void SyncSurveyWindows(ShipCertificate cert)
        {
            var pattern = cert.CertificateType?.PatternType ?? CertificatePatternType.Hssc5Year;

            if (cert.IsPermanent ||
                cert.IssueType == CertificateIssueType.Interim ||
                cert.IssueType == CertificateIssueType.ShortTerm ||
                cert.IssueType == CertificateIssueType.Conditional ||
                pattern == CertificatePatternType.Permanent ||
                pattern == CertificatePatternType.FixedExpiry ||
                pattern == CertificatePatternType.ShortTermOnly)
            {
                return;
            }

            if (!cert.CycleReferenceDate.HasValue)
                return;

            var cycleStart = cert.CycleReferenceDate.Value.Date;
            var expiry = cert.ExpiryDate?.Date ?? cycleStart.AddMonths(cert.CertificateType?.ValidityMonths ?? 60);

            if (pattern == CertificatePatternType.Hssc5Year)
            {
                // Büyük Klas Standardı: TAM 5 SATIR
                UpsertWindow(cert, SurveyWindowType.Annual1, 1, cycleStart.AddYears(1), cycleStart.AddYears(1).AddMonths(-3), cycleStart.AddYears(1).AddMonths(3));
                UpsertWindow(cert, SurveyWindowType.Annual2OrIntermediate, 2, cycleStart.AddYears(2), cycleStart.AddYears(2).AddMonths(-3), cycleStart.AddYears(2).AddMonths(3));
                UpsertWindow(cert, SurveyWindowType.Annual3OrIntermediate, 3, cycleStart.AddYears(3), cycleStart.AddYears(3).AddMonths(-3), cycleStart.AddYears(3).AddMonths(3));
                UpsertWindow(cert, SurveyWindowType.Annual4, 4, cycleStart.AddYears(4), cycleStart.AddYears(4).AddMonths(-3), cycleStart.AddYears(4).AddMonths(3));

                // Renewal: Bitiş tarihinden son 3 ay (+3 ay yok)
                UpsertWindow(cert, SurveyWindowType.Renewal, 5, expiry, expiry.AddMonths(-3), expiry);
            }
            else if (pattern == CertificatePatternType.Audit5YearInt)
            {
                // ISM / ISPS / MLC: Annual yok, sadece Intermediate (2-3. yıl) ve Renewal (son 3 ay)
                UpsertWindow(cert, SurveyWindowType.Intermediate, 1, cycleStart.AddYears(3), cycleStart.AddYears(2), cycleStart.AddYears(3));
                UpsertWindow(cert, SurveyWindowType.Renewal, 2, expiry, expiry.AddMonths(-3), expiry);
            }
        }
        private static void UpsertWindow(
            ShipCertificate cert,
            SurveyWindowType type,
            int stepIndex,
            DateTime dueDate,
            DateTime windowStart,
            DateTime windowEnd)
        {
            var existing = cert.SurveyWindows.FirstOrDefault(w => w.WindowType == type);
            if (existing != null)
            {
                // Tamamlanmış veya Intermediate tarafından kapatılmış geçmiş pencereye dokunma
                if (existing.CompletedDate.HasValue || existing.State == SurveyWindowState.SupersededByIntermediate)
                    return;

                existing.StepIndex = stepIndex;
                existing.DueDate = dueDate;
                existing.WindowStart = windowStart;
                existing.WindowEnd = windowEnd;
                return;
            }

            new CertificateSurveyWindow(cert.Session)
            {
                ShipCertificate = cert,
                WindowType = type,
                StepIndex = stepIndex,
                DueDate = dueDate,
                WindowStart = windowStart,
                WindowEnd = windowEnd,
                IsMandatory = true,
                State = SurveyWindowState.Planned
            };
        }

        private static void EvaluateWindowStates(ShipCertificate cert)
        {
            var today = DateTime.Today;

            // 1. Önce her pencerenin tarih/tamamlanma durumunu güncelle
            foreach (var w in cert.SurveyWindows)
            {
                if (w.State == SurveyWindowState.Waived || w.State == SurveyWindowState.SupersededByIntermediate)
                    continue;

                if (w.CompletedDate.HasValue)
                {
                    w.State = SurveyWindowState.Completed;
                    continue;
                }

                if (w.WindowEnd.HasValue && today > w.WindowEnd.Value.Date)
                {
                    w.State = SurveyWindowState.Overdue;
                }
                else if (w.WindowStart.HasValue && today >= w.WindowStart.Value.Date)
                {
                    w.State = SurveyWindowState.InWindow;
                }
                else
                {
                    w.State = SurveyWindowState.Planned;
                }
            }

            // 2. HSSC 5 satırlı kural: 2. yıl kapatıldığında 3. yıla otomatik yönlendirme notu düş
            var y2 = cert.SurveyWindows.FirstOrDefault(w => w.WindowType == SurveyWindowType.Annual2OrIntermediate);
            var y3 = cert.SurveyWindows.FirstOrDefault(w => w.WindowType == SurveyWindowType.Annual3OrIntermediate);

            if (y2 != null && y3 != null && y2.CompletedDate.HasValue && !y3.CompletedDate.HasValue)
            {
                if (string.Equals(y2.CompletedAs, "Intermediate", StringComparison.OrdinalIgnoreCase))
                {
                    y3.Note = "3rd Annual only (Intermediate completed in Year 2)";
                }
                else if (string.Equals(y2.CompletedAs, "Annual", StringComparison.OrdinalIgnoreCase))
                {
                    y3.Note = "Intermediate REQUIRED (Annual completed in Year 2)";
                }
            }
        }
        private static void EvaluateStatus(ShipCertificate cert, int expiringSoonDays)
        {
            if (cert.Status == CertificateLifecycleStatus.Cancelled)
                return;

            if (cert.IsPermanent)
            {
                cert.Status = CertificateLifecycleStatus.Valid;
                return;
            }

            if (!cert.ExpiryDate.HasValue)
            {
                cert.Status = CertificateLifecycleStatus.Draft;
                return;
            }

            var today = DateTime.Today;
            var expiry = cert.ExpiryDate.Value.Date;

            if (today > expiry)
            {
                cert.Status = CertificateLifecycleStatus.Expired;
                return;
            }

            if (cert.SurveyWindows.Any(w => w.IsMandatory && w.State == SurveyWindowState.Overdue))
            {
                cert.Status = CertificateLifecycleStatus.Suspended;
                return;
            }

            if ((expiry - today).TotalDays <= expiringSoonDays)
            {
                cert.Status = CertificateLifecycleStatus.ExpiringSoon;
                return;
            }

            cert.Status = cert.IssueType switch
            {
                CertificateIssueType.Interim => CertificateLifecycleStatus.InterimActive,
                CertificateIssueType.ShortTerm => CertificateLifecycleStatus.ShortTermActive,
                _ => CertificateLifecycleStatus.Valid
            };
        }

        /// <summary>
        /// SOLAS Reg. I/14 Renewal 3 Ay Kuralı:
        /// Renewal bitiş tarihinden önceki 3 ay içinde bittiyse yeni döngü eski ExpiryDate'ten başlar.
        /// 3 aydan daha erken bittiyse yeni döngü CompletedDate'ten başlar.
        /// </summary>
        public static DateTime CalculateNewCycleStartAfterRenewal(ShipCertificate cert, DateTime renewalCompletedDate)
        {
            var completed = renewalCompletedDate.Date;
            if (!cert.ExpiryDate.HasValue)
                return completed;

            var expiry = cert.ExpiryDate.Value.Date;
            var windowStart = expiry.AddMonths(-3);

            return (completed >= windowStart && completed <= expiry) ? expiry : completed;
        }
    }
}