using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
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
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(StoragePathRule));

            var rule = os.GetObjectsQuery<StoragePathRule>()
                .FirstOrDefault(r => r.EntityName == entityType.Name && r.RuleKey == ruleKey && r.IsActive)
                ?? throw new InvalidOperationException($"{entityType.Name} ({ruleKey}) için klasör kuralı tanımlı değil.");

            var segments = JsonSerializer.Deserialize<List<PathSegmentDto>>(rule.SegmentsJson) ?? new();
            string currentParentId = rule.RootFolderId;

            foreach (var seg in segments)
            {
                string rawName = seg.Type switch
                {
                    "static" => seg.Value,
                    "system" => seg.Value switch
                    {
                        "Year" => DateTime.UtcNow.Year.ToString(),
                        "Month" => DateTime.UtcNow.Month.ToString("00"),
                        _ => seg.Value
                    },
                    "field" => entityType.GetProperty(seg.Value)?.GetValue(entity)?.ToString() ?? "Unknown",
                    _ => seg.Value
                };

                string folderName = SanitizeFolderName(rawName);
                var result = await _driveService.EnsurePresetFolderAsync(
                    folderName,
                    parentFolderId: currentParentId,
                    presetKey: null,
                    ct: ct);

                currentParentId = result.Id;
            }

            return currentParentId;
        }

        private static string SanitizeFolderName(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "Unnamed";
            var invalid = new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };
            var clean = string.Concat(input.Trim().Select(c => invalid.Contains(c) ? '_' : c));
            return clean.Replace("  ", " ").Replace(" ", "_");
        }
    }
}