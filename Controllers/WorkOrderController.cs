using System;
using System.Collections.Generic;
using System.Linq;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.Modules.WORKORDER.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FarosAPI.WebApi.Modules.WORKORDER.Controllers
{
    [ApiController]
    [Route("api/workorders")]
    [Authorize]
    public class WorkOrderController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;

        public WorkOrderController(IObjectSpaceFactory objectSpaceFactory)
        {
            _objectSpaceFactory = objectSpaceFactory;
        }

        // 1. WorkOrder (JobRequest) oluştur + varsa başlangıç satırlarını (JobItem) ekle
        [HttpPost]
        public IActionResult Create([FromBody] CreateWorkOrderRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Title))
                return BadRequest(new { message = "WorkOrder başlığı (Title) zorunludur." });

            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(JobRequest));

            var wo = os.CreateObject<JobRequest>();
            wo.Title = req.Title.Trim();
            wo.RequestType = req.RequestType;
            wo.OriginType = req.OriginType;
            wo.Priority = req.Priority;
            wo.OperationStatus = WorkOrderOperationStatus.Open;
            wo.BillingStatus = WorkOrderBillingStatus.Unbilled;
            wo.CompanyOid = req.CompanyOid;
            wo.ShipOid = req.ShipOid;
            wo.FlagCode = req.FlagCode?.Trim().ToUpperInvariant();
            wo.CustomerReference = req.CustomerReference?.Trim();
            wo.SourceQuoteOid = req.SourceQuoteOid;
            wo.SourceQuoteRefCode = req.SourceQuoteRefCode?.Trim();
            wo.TargetDueDate = req.TargetDueDate;
            wo.AssignedUserOid = req.AssignedUserOid;
            wo.Notes = req.Notes;

            if (req.Items != null && req.Items.Count > 0)
            {
                int lineNo = 1;
                foreach (var itemReq in req.Items)
                {
                    var item = MapNewItem(os, wo, itemReq, lineNo++);
                    wo.Items.Add(item);
                }
            }

            os.CommitChanges();

            return Ok(MapWorkOrderResponse(wo));
        }

        // 2. Tekil WorkOrder ve tüm satırlarını getir
        [HttpGet("{oid:guid}")]
        public IActionResult GetById(Guid oid)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(JobRequest));
            var wo = os.GetObjectByKey<JobRequest>(oid);
            if (wo == null)
                return NotFound(new { message = "WorkOrder bulunamadı." });

            return Ok(MapWorkOrderResponse(wo));
        }

        // 3. Mevcut WorkOrder'a yeni satır (JobItem) ekle (SubFee / Main / AdHoc)
        [HttpPost("{workOrderOid:guid}/items")]
        public IActionResult AddItem(Guid workOrderOid, [FromBody] CreateJobItemRequest req)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(JobRequest));
            var wo = os.GetObjectByKey<JobRequest>(workOrderOid);
            if (wo == null)
                return NotFound(new { message = "WorkOrder bulunamadı." });

            var nextLineNo = wo.Items.Any() ? wo.Items.Max(x => x.LineNumber) + 1 : 1;
            var item = MapNewItem(os, wo, req, nextLineNo);
            wo.Items.Add(item);

            os.CommitChanges();

            return Ok(MapItemResponse(item));
        }

        // 4. Operasyon Hattı durum güncelleme (Billing hattını bloklamaz)
        [HttpPatch("{oid:guid}/operation-status")]
        public IActionResult UpdateOperationStatus(Guid oid, [FromBody] UpdateOperationStatusRequest req)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(JobRequest));
            var wo = os.GetObjectByKey<JobRequest>(oid);
            if (wo == null)
                return NotFound(new { message = "WorkOrder bulunamadı." });

            wo.OperationStatus = req.Status;
            if (req.Status == WorkOrderOperationStatus.Completed && !wo.CompletedDate.HasValue)
                wo.CompletedDate = DateTime.UtcNow;

            os.CommitChanges();

            return Ok(new
            {
                oid = wo.Oid,
                refCode = wo.RefCode,
                operationStatus = wo.OperationStatus,
                billingStatus = wo.BillingStatus,
                completedDate = wo.CompletedDate
            });
        }

        // 5. Account / Billing Hattı durum güncelleme (Operasyon hattını bloklamaz)
        [HttpPatch("{oid:guid}/billing-status")]
        public IActionResult UpdateBillingStatus(Guid oid, [FromBody] UpdateBillingStatusRequest req)
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(JobRequest));
            var wo = os.GetObjectByKey<JobRequest>(oid);
            if (wo == null)
                return NotFound(new { message = "WorkOrder bulunamadı." });

            wo.BillingStatus = req.Status;
            os.CommitChanges();

            return Ok(new
            {
                oid = wo.Oid,
                refCode = wo.RefCode,
                operationStatus = wo.OperationStatus,
                billingStatus = wo.BillingStatus
            });
        }

        // 6. Account / Unbilled kuyruğu (/account/unbilled)
        [HttpGet("account/unbilled")]
        public IActionResult GetUnbilledQueue()
        {
            using var os = _objectSpaceFactory.CreateObjectSpace(typeof(JobRequest));
            var list = os.GetObjectsQuery<JobRequest>()
                .Where(w => w.BillingStatus == WorkOrderBillingStatus.Unbilled
                         || w.BillingStatus == WorkOrderBillingStatus.PartiallyInvoiced)
                .OrderByDescending(w => w.OpenedDate)
                .ToList()
                .Select(MapWorkOrderResponse)
                .ToList();

            return Ok(list);
        }

        private static JobItem MapNewItem(IObjectSpace os, JobRequest wo, CreateJobItemRequest req, int lineNumber)
        {
            var item = os.CreateObject<JobItem>();
            item.JobRequest = wo;
            item.ParentJobItemOid = req.ParentJobItemOid;
            item.LineKind = req.LineKind;
            item.LineNumber = lineNumber;
            item.CatalogItemOid = req.CatalogItemOid;
            item.ServiceCode = req.ServiceCode?.Trim();
            item.ServiceName = req.ServiceName?.Trim();
            item.CategoryCode = req.CategoryCode?.Trim();
            item.FlagCode = (req.FlagCode ?? wo.FlagCode)?.Trim().ToUpperInvariant();
            item.TargetEntityOid = req.TargetEntityOid;
            item.TargetEntityName = req.TargetEntityName?.Trim();
            item.OperationStatus = JobItemOperationStatus.Open;
            item.BillingStatus = JobItemBillingStatus.Unbilled;
            item.VendorOid = req.VendorOid;
            item.VendorRateCardOid = req.VendorRateCardOid;
            item.CostAmount = req.CostAmount;
            item.CostCurrency = string.IsNullOrWhiteSpace(req.CostCurrency) ? "USD" : req.CostCurrency.Trim().ToUpperInvariant();
            item.Quantity = req.Quantity <= 0 ? 1 : req.Quantity;
            item.UnitSalePrice = req.UnitSalePrice;
            item.LockedUnitPrice = req.LockedUnitPrice;
            item.SaleCurrency = string.IsNullOrWhiteSpace(req.SaleCurrency) ? "USD" : req.SaleCurrency.Trim().ToUpperInvariant();
            item.ExchangeRateSnapshot = req.ExchangeRateSnapshot;
            item.SourceQuoteLineOid = req.SourceQuoteLineOid;
            item.DedupKey = req.DedupKey?.Trim();
            item.TriggeredBy = req.TriggeredBy?.Trim();
            item.TargetDueDate = req.TargetDueDate;
            item.Notes = req.Notes;
            return item;
        }

        private static object MapWorkOrderResponse(JobRequest wo) => new
        {
            oid = wo.Oid,
            refCode = wo.RefCode,
            title = wo.Title,
            requestType = wo.RequestType,
            originType = wo.OriginType,
            operationStatus = wo.OperationStatus,
            billingStatus = wo.BillingStatus,
            priority = wo.Priority,
            companyOid = wo.CompanyOid,
            shipOid = wo.ShipOid,
            flagCode = wo.FlagCode,
            customerReference = wo.CustomerReference,
            sourceQuoteOid = wo.SourceQuoteOid,
            sourceQuoteRefCode = wo.SourceQuoteRefCode,
            openedDate = wo.OpenedDate,
            targetDueDate = wo.TargetDueDate,
            completedDate = wo.CompletedDate,
            assignedUserOid = wo.AssignedUserOid,
            notes = wo.Notes,
            items = wo.Items.OrderBy(i => i.LineNumber).Select(MapItemResponse).ToList()
        };

        private static object MapItemResponse(JobItem i) => new
        {
            oid = i.Oid,
            parentJobItemOid = i.ParentJobItemOid,
            lineKind = i.LineKind,
            lineNumber = i.LineNumber,
            catalogItemOid = i.CatalogItemOid,
            serviceCode = i.ServiceCode,
            serviceName = i.ServiceName,
            categoryCode = i.CategoryCode,
            flagCode = i.FlagCode,
            targetEntityOid = i.TargetEntityOid,
            targetEntityName = i.TargetEntityName,
            operationStatus = i.OperationStatus,
            billingStatus = i.BillingStatus,
            vendorOid = i.VendorOid,
            vendorRateCardOid = i.VendorRateCardOid,
            costAmount = i.CostAmount,
            costCurrency = i.CostCurrency,
            quantity = i.Quantity,
            unitSalePrice = i.UnitSalePrice,
            lockedUnitPrice = i.LockedUnitPrice,
            saleCurrency = i.SaleCurrency,
            exchangeRateSnapshot = i.ExchangeRateSnapshot,
            sourceQuoteLineOid = i.SourceQuoteLineOid,
            dedupKey = i.DedupKey,
            triggeredBy = i.TriggeredBy,
            hasConflictWarning = i.HasConflictWarning,
            targetDueDate = i.TargetDueDate,
            completedDate = i.CompletedDate,
            notes = i.Notes
        };
    }

    public class CreateWorkOrderRequest
    {
        public string Title { get; set; }
        public WorkOrderRequestType RequestType { get; set; } = WorkOrderRequestType.CrewEnd;
        public WorkOrderOriginType OriginType { get; set; } = WorkOrderOriginType.Standard;
        public WorkOrderPriority Priority { get; set; } = WorkOrderPriority.Normal;
        public Guid? CompanyOid { get; set; }
        public Guid? ShipOid { get; set; }
        public string FlagCode { get; set; }
        public string CustomerReference { get; set; }
        public Guid? SourceQuoteOid { get; set; }
        public string SourceQuoteRefCode { get; set; }
        public DateTime? TargetDueDate { get; set; }
        public Guid? AssignedUserOid { get; set; }
        public string Notes { get; set; }
        public List<CreateJobItemRequest> Items { get; set; } = new();
    }

    public class CreateJobItemRequest
    {
        public Guid? ParentJobItemOid { get; set; }
        public JobItemLineKind LineKind { get; set; } = JobItemLineKind.Main;
        public Guid? CatalogItemOid { get; set; }
        public string ServiceCode { get; set; }
        public string ServiceName { get; set; }
        public string CategoryCode { get; set; }
        public string FlagCode { get; set; }
        public Guid? TargetEntityOid { get; set; }
        public string TargetEntityName { get; set; }
        public Guid? VendorOid { get; set; }
        public Guid? VendorRateCardOid { get; set; }
        public decimal CostAmount { get; set; }
        public string CostCurrency { get; set; } = "USD";
        public decimal Quantity { get; set; } = 1;
        public decimal? UnitSalePrice { get; set; }
        public decimal? LockedUnitPrice { get; set; }
        public string SaleCurrency { get; set; } = "USD";
        public decimal? ExchangeRateSnapshot { get; set; }
        public Guid? SourceQuoteLineOid { get; set; }
        public string DedupKey { get; set; }
        public string TriggeredBy { get; set; }
        public DateTime? TargetDueDate { get; set; }
        public string Notes { get; set; }
    }

    public class UpdateOperationStatusRequest
    {
        public WorkOrderOperationStatus Status { get; set; }
    }

    public class UpdateBillingStatusRequest
    {
        public WorkOrderBillingStatus Status { get; set; }
    }
}