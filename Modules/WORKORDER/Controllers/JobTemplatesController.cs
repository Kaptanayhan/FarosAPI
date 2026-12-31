using System;
using System.Linq;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.WORKORDER.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
#nullable enable

namespace FarosAPI.WebApi.Modules.WORKORDER.Controllers
{
    [ApiController]
    [Route("api/workorder/templates")]
    [Authorize]
    public class JobTemplatesController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;

        public JobTemplatesController(IObjectSpaceFactory objectSpaceFactory)
        {
            _objectSpaceFactory = objectSpaceFactory;
        }

        // 1. Şablondan Yükle (Load Draft -> ChecklistItem'lara kopyala)
        [HttpPost("{templateOid:guid}/apply/{ownerEntityName}/{ownerOid:guid}")]
        public IActionResult ApplyTemplate(Guid templateOid, string ownerEntityName, Guid ownerOid)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<JobTemplate>();
            var template = os.GetObjectByKey<JobTemplate>(templateOid);
            if (template == null)
                return NotFound(new { message = "Şablon bulunamadı." });

            var order = 10;
            foreach (var src in template.Items.OrderBy(i => i.SortOrder))
            {
                var item = os.CreateObject<ChecklistItem>();
                item.OwnerEntityName = ownerEntityName;
                item.OwnerOid = ownerOid;
                item.ItemType = "Requirement";
                item.Title = src.Title;
                item.IsMandatory = src.IsMandatory;
                item.SortOrder = src.SortOrder > 0 ? src.SortOrder : order;
                order += 10;
            }

            os.CommitChanges();

            return Ok(new
            {
                templateName = template.Name,
                description = template.Description,
                copiedCount = template.Items.Count,
                applicationFormCodesCsv = template.ApplicationFormCodesCsv,
                affectedTemplateCodesCsv = template.AffectedTemplateCodesCsv
            });
        }

        // 2. Mevcut İşten Şablon Kaydet (Save as Draft)
        [HttpPost("save-from/{ownerEntityName}/{ownerOid:guid}")]
        public IActionResult SaveAsDraft(
            string ownerEntityName,
            Guid ownerOid,
            [FromBody] SaveDraftRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Name))
                return BadRequest(new { message = "Şablon adı zorunludur." });

            using var os = _objectSpaceFactory.CreateObjectSpace<JobTemplate>();
            var template = os.CreateObject<JobTemplate>();
            template.Name = req.Name.Trim();
            template.Code = string.IsNullOrWhiteSpace(req.Code)
                ? req.Name.Trim().ToUpperInvariant().Replace(" ", "_")
                : req.Code.Trim().ToUpperInvariant();
            template.FlagCode = string.IsNullOrWhiteSpace(req.FlagCode) ? "GEN" : req.FlagCode.Trim().ToUpperInvariant();
            template.CatalogItemOid = req.CatalogItemOid;
            template.Description = req.Description;

            var existingItems = os.GetObjectsQuery<ChecklistItem>()
                .Where(c => c.OwnerEntityName == ownerEntityName && c.OwnerOid == ownerOid)
                .OrderBy(c => c.SortOrder)
                .ToList();

            var sort = 10;
            foreach (var src in existingItems)
            {
                var tItem = os.CreateObject<JobTemplateItem>();
                tItem.Template = template;
                tItem.Title = src.Title;
                tItem.IsMandatory = src.IsMandatory;
                tItem.SortOrder = sort;
                sort += 10;
            }

            os.CommitChanges();

            return Ok(new
            {
                oid = template.Oid,
                name = template.Name,
                itemCount = existingItems.Count
            });
        }

        public record SaveDraftRequest(
            string Name,
            string? Code,
            string? FlagCode,
            Guid CatalogItemOid,
            string? Description);
    }
}