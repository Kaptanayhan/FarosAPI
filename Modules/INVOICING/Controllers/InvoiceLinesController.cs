using System;
using System.Collections.Generic;
using System.Linq;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Core;
using FarosAPI.WebApi.Modules.INVOICING.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
#nullable enable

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

        // 1. Muhasebe Havuzu: Henüz gerçek faturaya bağlanmamış tüm satırlar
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
                .ToList()
                .Select(MapLine)
                .ToList();

            return Ok(items);
        }

        // 2. Evrensel Sekme: Belirli bir kayda (Endorsement, ShipCertificate, JobRequest vb.) ait InvoiceLine ve alt kalemleri
        [HttpGet("by-owner/{entityName}/{ownerOid:guid}")]
        public IActionResult GetByOwner(string entityName, Guid ownerOid)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<InvoiceLine>();
            var lines = os.GetObjectsQuery<InvoiceLine>()
                .Where(x => x.OwnerEntityName == entityName && x.OwnerOid == ownerOid)
                .OrderByDescending(x => x.CreatedOn)
                .ToList()
                .Select(MapLine)
                .ToList();

            return Ok(lines);
        }

        // 3. Yeni InvoiceLine oluştur (isteğe bağlı başlangıç alt kalemleriyle)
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
            line.Currency = string.IsNullOrWhiteSpace(req.Currency) ? "USD" : req.Currency;
            line.Status = InvoiceLineStatus.ReadyForBilling;
            line.Notes = req.Notes;

            if (req.Items != null && req.Items.Count > 0)
            {
                foreach (var it in req.Items)
                {
                    var item = os.CreateObject<InvoiceLineItem>();
                    item.InvoiceLine = line;
                    item.ItemKind = it.ItemKind;
                    item.CatalogItemOid = it.CatalogItemOid;
                    item.VendorOid = it.VendorOid ?? req.VendorOid;
                    item.CostAmount = it.CostAmount;
                    item.CostCurrency = string.IsNullOrWhiteSpace(it.CostCurrency) ? line.Currency : it.CostCurrency;
                    item.Description = it.Description;
                    item.Quantity = it.Quantity <= 0 ? 1 : it.Quantity;
                    item.UnitPrice = it.UnitPrice;
                    line.Items.Add(item);
                }
                line.TotalAmount = line.NetTotalAmount;
            }
            else
            {
                line.TotalAmount = req.TotalAmount > 0 ? req.TotalAmount : line.Quantity * line.UnitPrice;
            }

            os.CommitChanges();

            return Ok(MapLine(line));
        }

        // 4. Mevcut InvoiceLine altına yeni alt kalem (Servis, Resmi Harç, Kurye, Vergi, İndirim) ekle
        [HttpPost("{lineOid:guid}/items")]
        public IActionResult AddItem(Guid lineOid, [FromBody] CreateInvoiceLineItemRequest req)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<InvoiceLine>();
            var line = os.GetObjectByKey<InvoiceLine>(lineOid);
            if (line == null)
                return NotFound(new { message = "InvoiceLine bulunamadı." });

            var item = os.CreateObject<InvoiceLineItem>();
            item.InvoiceLine = line;
            item.ItemKind = req.ItemKind;
            item.CatalogItemOid = req.CatalogItemOid;
            item.VendorOid = req.VendorOid ?? line.VendorOid;
            item.CostAmount = req.CostAmount;
            item.CostCurrency = string.IsNullOrWhiteSpace(req.CostCurrency) ? line.Currency : req.CostCurrency;
            item.Description = req.Description;
            item.Quantity = req.Quantity <= 0 ? 1 : req.Quantity;
            item.UnitPrice = req.UnitPrice;

            line.Items.Add(item);
            line.TotalAmount = line.NetTotalAmount;
            os.CommitChanges();

            return Ok(MapLine(line));
        }

        // 5. Alt kalem sil ve toplamı güncelle
        [HttpDelete("items/{itemOid:guid}")]
        public IActionResult DeleteItem(Guid itemOid)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace<InvoiceLine>();
            var item = os.GetObjectByKey<InvoiceLineItem>(itemOid);
            if (item == null)
                return NotFound(new { message = "InvoiceLineItem bulunamadı." });

            var line = item.InvoiceLine;
            os.Delete(item);
            if (line != null)
                line.TotalAmount = line.NetTotalAmount;

            os.CommitChanges();
            return Ok(new { deleted = true, netTotalAmount = line?.NetTotalAmount ?? 0 });
        }

        private static object MapLine(InvoiceLine x) => new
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
            totalAmount = x.Items.Count > 0 ? x.NetTotalAmount : x.TotalAmount,
            x.Currency,
            x.Status,
            x.IsInvoiced,
            x.Notes,
            x.CreatedOn,
            items = x.Items.Select(i => new
            {
                i.Oid,
                i.ItemKind,
                i.CatalogItemOid,
                i.VendorOid,
                i.CostAmount,
                i.CostCurrency,
                i.Description,
                i.Quantity,
                i.UnitPrice,
                i.LineTotal
            }).ToList()
        };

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
            string? Notes,
            List<CreateInvoiceLineItemRequest>? Items);

        public record CreateInvoiceLineItemRequest(
            InvoiceLineItemKind ItemKind,
            Guid? CatalogItemOid,
            Guid? VendorOid,
            decimal CostAmount,
            string? CostCurrency,
            string Description,
            decimal Quantity,
            decimal UnitPrice);
    }
}