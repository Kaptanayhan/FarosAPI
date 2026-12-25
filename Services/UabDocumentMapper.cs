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
            var walletEl = value.TryGetProperty("wallet", out var w) && w.ValueKind == JsonValueKind.Object
                ? w
                : default;
            var walletNumber = (walletEl.ValueKind == JsonValueKind.Object ? GetString(walletEl, "number") : null)
                               ?? walletNumberInput?.Trim()
                               ?? string.Empty;

            // 1. Önce Crew'i bul veya oluştur
            var crew = FindCrew(os, identityNumber, walletNumber);
            if (crew == null)
            {
                crew = os.CreateObject<Crew>();
            }

            // Mevcut Crew alanlarınla birebir eşleşen property'leri doldur (isim farklıysa uyarla)
            TrySetProperty(crew, "IdentityNumber", identityNumber);
            TrySetProperty(crew, "WalletNumber", walletNumber);
            TrySetProperty(crew, "SeamanBookNo", walletNumber);
            TrySetProperty(crew, "FirstName", GetString(value, "name"));
            TrySetProperty(crew, "LastName", GetString(value, "surname"));
            TrySetProperty(crew, "Nationality", GetString(value, "nationality"));
            TrySetProperty(crew, "HarborName", GetString(value, "harborName"));
            TrySetProperty(crew, "UabLastSyncedAtUtc", DateTime.UtcNow);

            // Önemli: Oid'in DB'de kesinleşmesi için önce Crew'i kaydet
            os.CommitChanges();

            // 2. Mükerrer kaydı önlemek için bu Crew'e ait mevcut dokümanları çek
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
                string? storedKey = null)
            {
                var key = storedKey ?? fileName;
                var existing = existingDocs.FirstOrDefault(d =>
                    string.Equals(d.DocumentType, docType, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(d.StoredFileName, key, StringComparison.OrdinalIgnoreCase));

                bool isNew = existing == null;
                var target = existing ?? os.CreateObject<ManagedDocument>();

                target.OwnerEntityName = "Crew";
                target.OwnerOid = crew.Oid;
                target.DocumentType = docType;
                target.OriginalFileName = fileName;
                target.StoredFileName = key;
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

            // A) Cüzdan (Wallet)
            if (walletEl.ValueKind == JsonValueKind.Object)
            {
                var wNo = GetString(walletEl, "number") ?? walletNumber;
                UpsertDoc(
                    docType: "SEAMAN_BOOK",
                    fileName: $"Wallet - {wNo}",
                    issueDate: ParseTrDate(GetString(walletEl, "dateOfIssue")),
                    expiryDate: ParseTrDate(GetString(walletEl, "dateOfExpiry")),
                    rawItemJson: walletEl.GetRawText(),
                    storedKey: $"UAB_WALLET_{wNo}");
            }

            // B) Sertifikalar (Certificates)
            if (walletEl.ValueKind == JsonValueKind.Object &&
                walletEl.TryGetProperty("certificates", out var certs) &&
                certs.ValueKind == JsonValueKind.Array)
            {
                foreach (var cert in certs.EnumerateArray())
                {
                    var number = GetString(cert, "number") ?? Guid.NewGuid().ToString("N");
                    var name = GetString(cert, "name") ?? "Certificate";
                    var stcw = GetString(cert, "stcwRule") ?? string.Empty;
                    var issue = ParseTrDate(GetString(cert, "dateOfIssue"));
                    var expiry = ParseTrDate(GetString(cert, "dateOfExpiry"));

                    UpsertDoc(
                        docType: MapStcwToDocType(stcw, name),
                        fileName: $"{name} ({number})",
                        issueDate: issue,
                        expiryDate: expiry,
                        rawItemJson: cert.GetRawText(),
                        storedKey: $"UAB_CERT_{number}");
                }
            }

            // C) Yeterlikler (Competences)
            if (walletEl.ValueKind == JsonValueKind.Object &&
                walletEl.TryGetProperty("competences", out var comps) &&
                comps.ValueKind == JsonValueKind.Array)
            {
                foreach (var comp in comps.EnumerateArray())
                {
                    var accessNo = GetString(comp, "accessNo") ?? Guid.NewGuid().ToString("N");
                    var level = GetString(comp, "level") ?? "Competence";
                    var issue = ParseTrDate(GetString(comp, "dateOfCompetency"));
                    var expiry = ParseTrDate(GetString(comp, "validity"));

                    UpsertDoc(
                        docType: "COC",
                        fileName: $"{level} ({accessNo})",
                        issueDate: issue,
                        expiryDate: expiry,
                        rawItemJson: comp.GetRawText(),
                        storedKey: $"UAB_COMP_{accessNo}");
                }
            }

            // D) Eğitimler (Educations)
            if (walletEl.ValueKind == JsonValueKind.Object &&
                walletEl.TryGetProperty("educations", out var edus) &&
                edus.ValueKind == JsonValueKind.Array)
            {
                foreach (var edu in edus.EnumerateArray())
                {
                    var name = GetString(edu, "name") ?? "Education";
                    var corp = GetString(edu, "authorizedCorporationCode") ?? "UAB";
                    var completion = ParseTrDate(GetString(edu, "completionDate"));
                    var key = $"UAB_EDU_{corp}_{name}";
                    if (key.Length > 250) key = key[..250];

                    UpsertDoc(
                        docType: "EDUCATION",
                        fileName: name,
                        issueDate: completion,
                        expiryDate: null,
                        rawItemJson: edu.GetRawText(),
                        storedKey: key);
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

        private static string MapStcwToDocType(string stcwRule, string name)
        {
            var r = (stcwRule ?? string.Empty).ToUpperInvariant();
            if (r.Contains("VI/1")) return "STCW_BASIC";
            if (r.Contains("VI/2")) return "PSCRB_FRB";
            if (r.Contains("VI/3")) return "AFF";
            if (r.Contains("VI/4")) return "MEDICAL_TRAINING";
            if (r.Contains("VI/5")) return "SSO";
            if (r.Contains("VI/6")) return "SECURITY";
            if (r.Contains("V/1-1")) return "TANKER";
            if (r.Contains("II/4")) return "WATCHKEEPING";
            return "STCW_CERT";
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