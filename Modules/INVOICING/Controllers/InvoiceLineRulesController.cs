using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.Modules.INVOICING.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;

namespace FarosAPI.WebApi.Modules.INVOICING.Controllers
{
    [ApiController]
    [Route("api/invoicing/rules")]
    [Authorize]
    public class InvoiceLineRulesController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;

        public InvoiceLineRulesController(IObjectSpaceFactory objectSpaceFactory)
        {
            _objectSpaceFactory = objectSpaceFactory;
        }

        // Tüm InvoiceLineRule ayarlarını döner (React çark ekranı ve evrensel sekme kontrolü için)
        [HttpGet]
        public IActionResult GetAll()
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<InvoiceLineRule>();
            var list = os.GetObjectsQuery<InvoiceLineRule>()
                .OrderBy(x => x.EntityName)
                .Select(x => new
                {
                    x.Oid,
                    x.EntityName,
                    x.DescriptionTemplate,
                    x.DefaultCurrency,
                    x.IsInvoiceLineEnabled
                })
                .ToList();

            return Ok(list);
        }

        // Tekil entity için sekme açık mı & şablon nedir?
        [HttpGet("{entityName}")]
        public IActionResult GetByEntity(string entityName)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<InvoiceLineRule>();
            var rule = os.GetObjectsQuery<InvoiceLineRule>()
                .FirstOrDefault(x => x.EntityName.ToLower() == entityName.Trim().ToLower());

            if (rule == null)
            {
                return Ok(new
                {
                    entityName,
                    isInvoiceLineEnabled = false,
                    descriptionTemplate = "",
                    defaultCurrency = "USD"
                });
            }

            return Ok(new
            {
                rule.Oid,
                rule.EntityName,
                rule.IsInvoiceLineEnabled,
                rule.DescriptionTemplate,
                rule.DefaultCurrency
            });
        }
    }
}