using DevExpress.ExpressApp;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.BusinessObjects.Attributes;
using FarosAPI.WebApi.Services.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace FarosAPI.WebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/storage-rules")]
    public class StorageRulesController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;
        private readonly GoogleDriveService _driveService;

        public StorageRulesController(
            IObjectSpaceFactory objectSpaceFactory,
            GoogleDriveService driveService)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _driveService = driveService;
        }

        [HttpGet("metadata")]
        public async Task<IActionResult> GetMetadata(CancellationToken ct)
        {
            var topFolders = await _driveService.GetTopLevelFoldersAsync(ct);
            var driveRoots = topFolders.Select(f => new { id = f.Id, name = f.Name }).ToList();

            var assembly = typeof(FolderEnabledAttribute).Assembly;
            var entities = assembly.GetTypes()
                .Where(t => t.GetCustomAttribute<FolderEnabledAttribute>() != null)
                .Select(t => new
                {
                    entityName = t.Name,
                    displayName = t.GetCustomAttribute<FolderEnabledAttribute>()!.DisplayName,
                    fields = t.GetProperties()
                        .Where(p => p.GetCustomAttribute<PathFieldAttribute>() != null)
                        .Select(p => new
                        {
                            key = p.Name,
                            label = p.GetCustomAttribute<PathFieldAttribute>()!.Label
                        }).ToList()
                }).ToList();

            var systemFields = new[]
            {
                new { key = "Year", label = "Yıl (2026)" },
                new { key = "Month", label = "Ay (12)" }
            };

            return Ok(new { driveRoots, entities, systemFields });
        }

        [HttpGet]
        public IActionResult GetAll()
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(StoragePathRule));

            var rules = os.GetObjectsQuery<StoragePathRule>()
                .ToList()
                .Select(r => new
                {
                    oid = r.Oid,
                    entityName = r.EntityName,
                    ruleKey = r.RuleKey,
                    rootFolderId = r.RootFolderId,
                    rootFolderName = r.RootFolderName,
                    segments = string.IsNullOrEmpty(r.SegmentsJson)
                        ? new List<PathSegmentDto>()
                        : JsonSerializer.Deserialize<List<PathSegmentDto>>(r.SegmentsJson),
                    isActive = r.IsActive
                }).ToList();

            return Ok(rules);
        }

        [HttpPost]
        public IActionResult Save([FromBody] SaveRuleRequest req)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(StoragePathRule));

            var rule = os.GetObjectsQuery<StoragePathRule>()
                .FirstOrDefault(r => r.EntityName == req.EntityName && r.RuleKey == req.RuleKey)
                ?? os.CreateObject<StoragePathRule>();

            rule.EntityName = req.EntityName;
            rule.RuleKey = string.IsNullOrWhiteSpace(req.RuleKey) ? "Default" : req.RuleKey;
            rule.RootFolderId = req.RootFolderId;
            rule.RootFolderName = req.RootFolderName;
            rule.SegmentsJson = JsonSerializer.Serialize(req.Segments ?? new());
            rule.IsActive = req.IsActive;

            os.CommitChanges();
            return Ok(new { rule.Oid, message = "Kaydedildi" });
        }

        [HttpPost("open/{entityName}/{entityOid}")]
        public async Task<IActionResult> OpenOrCreateFolder(
            string entityName,
            Guid entityOid,
            [FromQuery] string ruleKey = "Default",
            [FromServices] DocumentStorageService storageService = null,
            CancellationToken ct = default)
        {
            var entityType = typeof(FolderEnabledAttribute).Assembly.GetTypes()
                .FirstOrDefault(t => t.Name.Equals(entityName, StringComparison.OrdinalIgnoreCase)
                                     && t.GetCustomAttribute<FolderEnabledAttribute>() != null);

            if (entityType == null)
                return NotFound($"'{entityName}' için klasör özelliği aktif değil.");

            using var os = _objectSpaceFactory.CreateObjectSpace(entityType);
            var entity = os.GetObjectByKey(entityType, entityOid);

            if (entity == null)
                return NotFound($"{entityName} kaydı bulunamadı.");

            try
            {
                var folderId = await storageService.EnsurePathAsync(entity, ruleKey, ct);
                var folderUrl = $"https://drive.google.com/drive/folders/{folderId}";
                return Ok(new { folderId, folderUrl });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { code = "RULE_NOT_CONFIGURED", message = ex.Message });
            }
        }
    }

    public class SaveRuleRequest
    {
        public string EntityName { get; set; }
        public string RuleKey { get; set; } = "Default";
        public string RootFolderId { get; set; }
        public string RootFolderName { get; set; }
        public List<PathSegmentDto> Segments { get; set; }
        public bool IsActive { get; set; } = true;
    }
}