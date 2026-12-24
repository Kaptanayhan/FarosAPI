using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.BusinessObjects;

namespace FarosAPI.WebApi.Services.Google
{
    public class DocumentStorageService
    {
        private readonly GoogleDriveService _driveService;
        private readonly IObjectSpaceFactory _objectSpaceFactory;

        public DocumentStorageService(
            GoogleDriveService driveService,
            IObjectSpaceFactory objectSpaceFactory)
        {
            _driveService = driveService;
            _objectSpaceFactory = objectSpaceFactory;
        }

        public async Task<string> EnsurePathAsync(
            object entity,
            string ruleKey = "Default",
            CancellationToken ct = default)
        {
            var entityType = entity.GetType();
            var entityOid = (Guid)(entityType.GetProperty("Oid")?.GetValue(entity) ?? Guid.Empty);

            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(StoragePathRule));

            // 1. Önce DB'de kayıtlı mı kontrol et (varsa Drive API'ye hiç gitme)
            if (entityOid != Guid.Empty)
            {
                var existing = os.GetObjectsQuery<EntityStorageFolder>()
                    .FirstOrDefault(x => x.EntityName == entityType.Name
                                      && x.EntityOid == entityOid
                                      && x.RuleKey == ruleKey);

                if (existing != null && !string.IsNullOrWhiteSpace(existing.FolderId))
                    return existing.FolderId;
            }

            // 2. Yoksa kuralı al ve Drive'da oluştur
            var rule = os.GetObjectsQuery<StoragePathRule>()
                .FirstOrDefault(r => r.EntityName == entityType.Name && r.RuleKey == ruleKey && r.IsActive)
                ?? throw new InvalidOperationException($"{entityType.Name} ({ruleKey}) için klasör kuralı tanımlı değil.");

            var segments = JsonSerializer.Deserialize<List<PathSegmentDto>>(rule.SegmentsJson) ?? new();
            string currentParentId = rule.RootFolderId;

            foreach (var seg in segments)
            {
                string rawName = seg.Type switch
                {
                    "static" => ResolveTemplate(seg.Value, entity, entityType),
                    "system" => seg.Value switch
                    {
                        "Year" => DateTime.UtcNow.Year.ToString(),
                        "Month" => DateTime.UtcNow.Month.ToString("00"),
                        _ => seg.Value
                    },
                    "field" => entityType.GetProperty(seg.Value)?.GetValue(entity)?.ToString() ?? "Unknown",
                    _ => ResolveTemplate(seg.Value, entity, entityType)
                };

                string folderName = SanitizeFolderName(rawName);
                var result = await _driveService.EnsurePresetFolderAsync(
                    folderName,
                    parentFolderId: currentParentId,
                    presetKey: null,
                    ct: ct);

                currentParentId = result.Id;
            }

            // 3. Oluşan son klasörün ID ve URL'sini DB'ye kaydet
            if (entityOid != Guid.Empty && !string.IsNullOrWhiteSpace(currentParentId))
            {
                var record = os.CreateObject<EntityStorageFolder>();
                record.EntityName = entityType.Name;
                record.EntityOid = entityOid;
                record.RuleKey = ruleKey;
                record.FolderId = currentParentId;
                record.FolderUrl = $"https://drive.google.com/drive/folders/{currentParentId}";
                record.LastSyncedAtUtc = DateTime.UtcNow;
                os.CommitChanges();
            }

            return currentParentId;
        }

        private static string ResolveTemplate(string template, object entity, Type entityType)
        {
            if (string.IsNullOrWhiteSpace(template))
                return "Unnamed";

            return Regex.Replace(template, @"\{([^}]+)\}", match =>
            {
                string key = match.Groups[1].Value.Trim();

                if (key == "Year") return DateTime.UtcNow.Year.ToString();
                if (key == "Month") return DateTime.UtcNow.Month.ToString("00");

                var prop = entityType.GetProperty(key);
                return prop?.GetValue(entity)?.ToString() ?? "Unknown";
            });
        }

        private static string SanitizeFolderName(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "Unnamed";
            var invalid = new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };
            var clean = string.Concat(input.Trim().Select(c => invalid.Contains(c) ? '_' : c));
            return Regex.Replace(clean, @"\s+", " ").Trim();
        }
    }
}