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
                var existing = existingDocs.FirstOrDefault(d =>
                    string.Equals(d.DocumentType, docType, StringComparison.OrdinalIgnoreCase) &&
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

                    UpsertDoc(
                        docType: "STCW",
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

            // 2. ÖNCELİK: Yeterlikler (Competences - COC / GMDSS)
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

                    var isGmdss = level.Contains("GMDSS", StringComparison.OrdinalIgnoreCase)
                                  || (stcw?.Contains("IV/2", StringComparison.OrdinalIgnoreCase) ?? false);

                    var desc = BuildCompetenceDescription(comp, stcw);

                    UpsertDoc(
                        docType: isGmdss ? "GMDSS" : "COC",
                        fileName: ExtractEnglishCapacity(comp, level),
                        issueDate: issue,
                        expiryDate: expiry,
                        rawItemJson: comp.GetRawText(),
                        storedKey: $"UAB_COMP_{accessNo}",
                        documentNumber: accessNo,
                        issuingAuthority: approvedBy ?? harborName,
                        description: desc);
                }
            }

            // 3. ÖNCELİK: Cüzdan (Seaman's Book)
            if (walletEl.ValueKind == JsonValueKind.Object)
            {
                var wNo = GetString(walletEl, "number") ?? walletNumber;
                var status = GetString(walletEl, "statusId");

                UpsertDoc(
                    docType: "SEAMAN_BOOK",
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