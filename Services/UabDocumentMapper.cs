using DevExpress.ExpressApp;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Modules.CREW.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
#nullable enable

namespace FarosAPI.WebApi.Services
{
    public class UabSyncResult
    {
        public Guid CrewOid { get; set; }
        public int AddedCount { get; set; }
        public int UpdatedCount { get; set; }
        public int TotalDocuments { get; set; }
    }

    public static class UabDocumentMapper
    {
        public static UabSyncResult SyncCrewAndDocuments(
            IObjectSpace os,
            string rawJson,
            string? identityNumberInput = null,
            string? walletNumberInput = null)
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (!doc.RootElement.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("UAB yanıtında 'value' nesnesi bulunamadı.");

            var identityNumber = GetString(value, "identityNumber") ?? identityNumberInput?.Trim() ?? string.Empty;
            var harborName = GetString(value, "harborName");
            var walletEl = value.TryGetProperty("wallet", out var w) && w.ValueKind == JsonValueKind.Object
                ? w
                : default;
            var walletNumber = (walletEl.ValueKind == JsonValueKind.Object ? GetString(walletEl, "number") : null)
                               ?? walletNumberInput?.Trim()
                               ?? string.Empty;

            // 1. Önce Crew'i bul veya oluştur
            var crew = FindCrew(os, identityNumber, walletNumber) ?? os.CreateObject<Crew>();

            TrySetProperty(crew, "IdentityNumber", identityNumber);
            TrySetProperty(crew, "WalletNumber", walletNumber);
            TrySetProperty(crew, "SeamanBookNo", walletNumber);
            TrySetProperty(crew, "FirstName", GetString(value, "name"));
            TrySetProperty(crew, "LastName", GetString(value, "surname"));
            TrySetProperty(crew, "Nationality", GetString(value, "nationality"));
            TrySetProperty(crew, "HarborName", harborName);
            var photoFile = GetString(value, "photo");
            if (!string.IsNullOrWhiteSpace(photoFile))
            {
                var photoUrl = photoFile.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? photoFile
                    : $"https://gemiadami.uab.gov.tr/api/files/{photoFile}";

                TrySetProperty(crew, "PhotoUrl", photoUrl);
            }
            TrySetProperty(crew, "UabLastSyncedAtUtc", DateTime.UtcNow);

            os.CommitChanges();

            // 2. Mevcut dokümanları çek
            var existingDocs = os.GetObjectsQuery<ManagedDocument>()
                .Where(d => d.OwnerEntityName == "Crew" && d.OwnerOid == crew.Oid)
                .ToList();

            int added = 0;
            int updated = 0;

            void UpsertDoc(
                string docType,
                string fileName,
                DateTime? issueDate,
                DateTime? expiryDate,
                string rawItemJson,
                string storedKey,
                string? documentNumber = null,
                string? issuingAuthority = null,
                string? description = null)
            {
                // Önce aynı UAB StoredFileName'i bul (DocumentType değiştiyse mükerrer açmasın, güncellesin)
                var existing = existingDocs.FirstOrDefault(d =>
                    string.Equals(d.StoredFileName, storedKey, StringComparison.OrdinalIgnoreCase));

                bool isNew = existing == null;
                var target = existing ?? os.CreateObject<ManagedDocument>();

                target.OwnerEntityName = "Crew";
                target.OwnerOid = crew.Oid;
                target.DocumentType = docType;
                target.OriginalFileName = Truncate(fileName, 255);
                target.StoredFileName = Truncate(storedKey, 255);
                target.DocumentNumber = Truncate(documentNumber, 100);
                target.IssuingAuthority = Truncate(issuingAuthority, 200);
                target.Description = Truncate(description, 500);
                target.MimeType = "application/json";
                target.IssueDate = issueDate;
                target.ExpiryDate = expiryDate;
                target.OcrStatus = "Completed";
                target.OcrRawJson = rawItemJson;
                target.UploadedAtUtc = DateTime.UtcNow;

                if (isNew)
                {
                    existingDocs.Add(target);
                    added++;
                }
                else
                {
                    updated++;
                }
            }

            // 1. ÖNCELİK: STCW Sertifikaları (Certificates)
            if (walletEl.ValueKind == JsonValueKind.Object &&
                walletEl.TryGetProperty("certificates", out var certs) &&
                certs.ValueKind == JsonValueKind.Array)
            {
                foreach (var cert in certs.EnumerateArray())
                {
                    var issue = ParseTrDate(GetString(cert, "dateOfIssue"));
                    if (issue == null) continue;

                    var number = GetString(cert, "number") ?? Guid.NewGuid().ToString("N");
                    var trName = GetString(cert, "name") ?? "Certificate";
                    var enName = GetString(cert, "internationalName");
                    var displayName = !string.IsNullOrWhiteSpace(enName) ? enName : trName;
                    var stcw = GetString(cert, "stcwRule");
                    var expiry = ParseTrDate(GetString(cert, "dateOfExpiry"));

                    var mappedDocType = ResolveDocTypeFromStcw(stcw, displayName, "STCW");

                    UpsertDoc(
                        docType: mappedDocType,
                        fileName: displayName,
                        issueDate: issue,
                        expiryDate: expiry,
                        rawItemJson: cert.GetRawText(),
                        storedKey: $"UAB_CERT_{number}",
                        documentNumber: number,
                        issuingAuthority: harborName,
                        description: stcw);
                }
            }

            // 2. ÖNCELİK: Yeterlikler (Competences - COC / GMDSS / CoP)
            if (walletEl.ValueKind == JsonValueKind.Object &&
                walletEl.TryGetProperty("competences", out var comps) &&
                comps.ValueKind == JsonValueKind.Array)
            {
                foreach (var comp in comps.EnumerateArray())
                {
                    var issue = ParseTrDate(GetString(comp, "dateOfCompetency"));
                    if (issue == null) continue;

                    var accessNo = GetString(comp, "accessNo") ?? Guid.NewGuid().ToString("N");
                    var level = GetString(comp, "level") ?? "Competence";
                    var stcw = GetString(comp, "stcwRule");
                    var approvedBy = GetString(comp, "approvedBy");
                    var expiry = ParseTrDate(GetString(comp, "validity"));

                    var englishCapacity = ExtractEnglishCapacity(comp, level);
                    var isGmdss = level.Contains("GMDSS", StringComparison.OrdinalIgnoreCase)
                                  || (stcw?.Contains("IV/2", StringComparison.OrdinalIgnoreCase) ?? false);

                    var fallbackType = isGmdss ? "GMDSS_GOC" : "COC";
                    var mappedDocType = ResolveDocTypeFromStcw(stcw, englishCapacity, fallbackType);

                    var desc = BuildCompetenceDescription(comp, stcw);

                    UpsertDoc(
                        docType: mappedDocType,
                        fileName: englishCapacity,
                        issueDate: issue,
                        expiryDate: expiry,
                        rawItemJson: comp.GetRawText(),
                        storedKey: $"UAB_COMP_{accessNo}",
                        documentNumber: accessNo,
                        issuingAuthority: approvedBy ?? harborName,
                        description: desc);
                }
            }

            // 3. ÖNCELİK: Cüzdan (Seaman's Book) — DOC_TYPE_CREW standardı: SEAMANS_BOOK
            if (walletEl.ValueKind == JsonValueKind.Object)
            {
                var wNo = GetString(walletEl, "number") ?? walletNumber;
                var status = GetString(walletEl, "statusId");

                UpsertDoc(
                    docType: "SEAMANS_BOOK",
                    fileName: "Seaman's Book",
                    issueDate: ParseTrDate(GetString(walletEl, "dateOfIssue")),
                    expiryDate: ParseTrDate(GetString(walletEl, "dateOfExpiry")),
                    rawItemJson: walletEl.GetRawText(),
                    storedKey: $"UAB_WALLET_{wNo}",
                    documentNumber: wNo,
                    issuingAuthority: harborName,
                    description: status);
            }

            // 4. ÖNCELİK: Eğitimler (Educations / Courses) — completionDate boşsa atla
            if (walletEl.ValueKind == JsonValueKind.Object &&
                walletEl.TryGetProperty("educations", out var edus) &&
                edus.ValueKind == JsonValueKind.Array)
            {
                foreach (var edu in edus.EnumerateArray())
                {
                    var completion = ParseTrDate(GetString(edu, "completionDate"));
                    if (completion == null) continue;

                    var trName = GetString(edu, "name") ?? "Education";
                    var enName = GetString(edu, "internationalName");
                    var displayName = !string.IsNullOrWhiteSpace(enName) ? enName : trName;
                    var corp = GetString(edu, "authorizedCorporationCode") ?? "UAB";
                    var key = Truncate($"UAB_EDU_{corp}_{displayName}", 250)!;

                    UpsertDoc(
                        docType: "Certificates",
                        fileName: displayName,
                        issueDate: completion,
                        expiryDate: null,
                        rawItemJson: edu.GetRawText(),
                        storedKey: key,
                        documentNumber: null,
                        issuingAuthority: corp,
                        description: trName);
                }
            }

            os.CommitChanges();

            return new UabSyncResult
            {
                CrewOid = crew.Oid,
                AddedCount = added,
                UpdatedCount = updated,
                TotalDocuments = existingDocs.Count
            };
        }

        private static string ResolveDocTypeFromStcw(string? stcwRule, string? internationalName, string fallback)
        {
            var rule = (stcwRule ?? string.Empty).ToUpperInvariant();
            var name = (internationalName ?? string.Empty).ToUpperInvariant();

            // 1. Güverte & Makine Yeterlik / Tayfa (CoP)
            if (rule.Contains("II/5") || name.Contains("ABLE SEAFARER DECK")) return "COP_AB_DECK";
            if (rule.Contains("III/5") || name.Contains("ABLE SEAFARER ENGINE")) return "COP_AB_ENGINE";
            if (rule.Contains("II/4") || name.Contains("NAVIGATIONAL WATCHKEEPING")) return "COP_RFPNW";
            if (rule.Contains("III/4") || name.Contains("ENGINEERING WATCH")) return "COP_RFPEW";

            // 2. GMDSS
            if (rule.Contains("IV/2") || name.Contains("GMDSS")) return "GMDSS_GOC";

            // 3. Güvenlik (STCW VI/5 & VI/6)
            if (rule.Contains("VI/5") || name.Contains("SHIP SECURITY OFFICER")) return "SSO";
            if (rule.Contains("VI/6, PAR. 4") || rule.Contains("VI/6, PAR. 6") || name.Contains("DESIGNATED SECURITY DUTIES")) return "DSD";
            if (rule.Contains("VI/6, PAR. 1") || name.Contains("SECURITY AWARENESS")) return "PSA";

            // 4. Temel & İleri Emniyet (STCW VI/1 – VI/4)
            if (rule.Contains("VI/1") || name.Contains("ELEMENTARY FIRST AID") || name.Contains("FIRE PREVENTION") || name.Contains("PERSONAL SAFETY") || name.Contains("PERSONAL SURVIVAL")) return "BST";
            if (rule.Contains("VI/2, PAR. 2") || name.Contains("FAST RESCUE")) return "FRB";
            if (rule.Contains("VI/2") || name.Contains("SURVIVAL CRAFT")) return "PSCRB";
            if (rule.Contains("VI/3") || name.Contains("ADVANCED FIRE FIGHTING")) return "AFF";
            if (rule.Contains("VI/4, PAR. 1") || name.Contains("MEDICAL FIRST AID")) return "MFA";
            if (rule.Contains("VI/4, PAR. 2") || name.Contains("MEDICAL CARE")) return "MECA";

            // 5. Tanker (STCW V/1)
            if (rule.Contains("V/1-1") && name.Contains("BASIC")) return "TANKER_BT_OC";
            if (rule.Contains("V/1-1") && name.Contains("ADVANCED") && name.Contains("OIL")) return "TANKER_AT_OIL";
            if (rule.Contains("V/1-1") && name.Contains("ADVANCED") && name.Contains("CHEMICAL")) return "TANKER_AT_CHEM";
            if (rule.Contains("V/1-2") && name.Contains("BASIC")) return "TANKER_BT_GAS";
            if (rule.Contains("V/1-2") && name.Contains("ADVANCED")) return "TANKER_AT_GAS";

            // 6. Özel / MLC
            if (rule.Contains("3.2") || name.Contains("COOK")) return "COOK_CERT";
            if (rule.Contains("V/4") || name.Contains("POLAR")) return "POLAR_CODE";
            if (name.Contains("ECDIS")) return "ECDIS";
            if (name.Contains("HIGH VOLTAGE")) return "HIGH_VOLTAGE";

            return fallback;
        }

        private static string ExtractEnglishCapacity(JsonElement comp, string fallbackLevel)
        {
            if (comp.TryGetProperty("definitions", out var defs) && defs.ValueKind == JsonValueKind.Array)
            {
                foreach (var d in defs.EnumerateArray())
                {
                    var cap = GetString(d, "capacity");
                    if (!string.IsNullOrWhiteSpace(cap))
                    {
                        var parts = cap.Split('/');
                        return parts.Length > 1 ? parts[^1].Trim() : cap.Trim();
                    }
                }
            }
            return fallbackLevel;
        }

        private static string? BuildCompetenceDescription(JsonElement comp, string? stcwRule)
        {
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(stcwRule))
                lines.Add($"STCW: {stcwRule}");

            if (comp.TryGetProperty("definitions", out var defs) && defs.ValueKind == JsonValueKind.Array)
            {
                foreach (var d in defs.EnumerateArray())
                {
                    var lim = CleanPunctuation(GetString(d, "limitationsApplying"));
                    if (!string.IsNullOrWhiteSpace(lim))
                        lines.Add($"Limit: {lim}");
                }
            }

            if (comp.TryGetProperty("operations", out var ops) && ops.ValueKind == JsonValueKind.Array)
            {
                foreach (var op in ops.EnumerateArray())
                {
                    var fn = CleanPunctuation(GetString(op, "function"));
                    var lvl = CleanPunctuation(GetString(op, "level"));
                    var lim = CleanPunctuation(GetString(op, "limitations"));
                    var parts = new[] { fn, lvl, lim }.Where(p => !string.IsNullOrWhiteSpace(p));
                    var joined = string.Join(" | ", parts);
                    if (!string.IsNullOrWhiteSpace(joined))
                        lines.Add(joined);
                }
            }

            return lines.Count > 0 ? string.Join(" ; ", lines) : null;
        }

        private static string? CleanPunctuation(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var cleaned = value.Trim(' ', ',', ';', '/');
            return string.IsNullOrWhiteSpace(cleaned) ? null : cleaned;
        }

        private static string? Truncate(string? value, int maxLen)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= maxLen ? value : value[..maxLen];
        }

        private static Crew? FindCrew(IObjectSpace os, string identityNumber, string walletNumber)
        {
            var all = os.GetObjectsQuery<Crew>().ToList();
            return all.FirstOrDefault(c =>
                (!string.IsNullOrEmpty(identityNumber) &&
                 string.Equals(GetPropString(c, "IdentityNumber"), identityNumber, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(walletNumber) &&
                 (string.Equals(GetPropString(c, "WalletNumber"), walletNumber, StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(GetPropString(c, "SeamanBookNo"), walletNumber, StringComparison.OrdinalIgnoreCase))));
        }

        private static DateTime? ParseTrDate(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            if (DateTime.TryParseExact(value.Trim(), "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                return dt;
            return DateTime.TryParse(value, new CultureInfo("tr-TR"), DateTimeStyles.None, out dt) ? dt : null;
        }

        private static string? GetString(JsonElement el, string prop)
        {
            return el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String
                ? p.GetString()?.Trim()
                : null;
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

        private static string? GetPropString(object target, string propName)
        {
            var pi = target.GetType().GetProperty(propName);
            return pi?.GetValue(target) as string;
        }
    }
}