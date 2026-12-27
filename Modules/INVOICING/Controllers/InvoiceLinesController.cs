using System;
using System.Linq;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.Modules.INVOICING.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FarosAPI.WebApi.Modules.INVOICING.Controllers
{
    [ApiController]
    [Route("api/invoicing/invoice-lines")]
    [Authorize]
    public class InvoiceLinesController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;

        public InvoiceLinesController(IObjectSpaceFactory objectSpaceFactory)
        {
            _objectSpaceFactory = objectSpaceFactory;
        }

        // Muhasebe Havuzu: Henüz gerçek faturaya bağlanmamış tüm satırlar
        [HttpGet("unbilled")]
        public IActionResult GetUnbilled(
            [FromQuery] Guid? companyOid = null,
            [FromQuery] Guid? workOrderOid = null,
            [FromQuery] Guid? shipOid = null)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<InvoiceLine>();
            var query = os.GetObjectsQuery<InvoiceLine>()
                .Where(x => x.InvoiceOid == null && x.Status != InvoiceLineStatus.Cancelled);

            if (companyOid.HasValue)
                query = query.Where(x => x.CompanyOid == companyOid.Value);
            if (workOrderOid.HasValue)
                query = query.Where(x => x.WorkOrderOid == workOrderOid.Value);
            if (shipOid.HasValue)
                query = query.Where(x => x.ShipOid == shipOid.Value);

            var items = query
                .OrderByDescending(x => x.CreatedOn)
                .Select(x => new
                {
                    x.Oid,
                    x.OwnerEntityName,
                    x.OwnerOid,
                    x.WorkOrderOid,
                    x.CatalogItemOid,
                    x.FlagCode,
                    x.CompanyOid,
                    x.ShipOid,
                    x.VendorOid,
                    x.Description,
                    x.Quantity,
                    x.UnitPrice,
                    x.TotalAmount,
                    x.Currency,
                    x.Status,
                    x.IsInvoiced,
                    x.CreatedOn
                })
                .ToList();

            return Ok(items);
        }

        // Operasyon tarafından hazır fatura satırı bırakma (Endorsement, ShipCertificate, JobRequest)
        [HttpPost]
        public IActionResult Create([FromBody] CreateInvoiceLineRequest req)
        {
            if (req.CatalogItemOid == Guid.Empty)
                return BadRequest(new { message = "CatalogItemOid zorunludur." });

            using var os = _objectSpaceFactory.CreateObjectSpace<InvoiceLine>();
            var line = os.CreateObject<InvoiceLine>();
            line.OwnerEntityName = req.OwnerEntityName;
            line.OwnerOid = req.OwnerOid;
            line.WorkOrderOid = req.WorkOrderOid;
            line.CatalogItemOid = req.CatalogItemOid;
            line.FlagCode = req.FlagCode;
            line.CompanyOid = req.CompanyOid;
            line.ShipOid = req.ShipOid;
            line.VendorOid = req.VendorOid;
            line.Description = req.Description;
            line.Quantity = req.Quantity <= 0 ? 1 : req.Quantity;
            line.UnitPrice = req.UnitPrice;
            line.TotalAmount = req.TotalAmount > 0 ? req.TotalAmount : line.Quantity * line.UnitPrice;
            line.Currency = string.IsNullOrWhiteSpace(req.Currency) ? "USD" : req.Currency;
            line.Status = InvoiceLineStatus.ReadyForBilling;
            line.Notes = req.Notes;

            os.CommitChanges();

            return Ok(new
            {
                line.Oid,
                line.Status,
                line.TotalAmount,
                line.Currency
            });
        }

        public record CreateInvoiceLineRequest(
            string OwnerEntityName,
            Guid OwnerOid,
            Guid? WorkOrderOid,
            Guid CatalogItemOid,
            string? FlagCode,
            Guid? CompanyOid,
            Guid? ShipOid,
            Guid? VendorOid,
            string Description,
            decimal Quantity,
            decimal UnitPrice,
            decimal TotalAmount,
            string? Currency,
            string? Notes);
    }
}