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
            wo.Notes = req.Notes;
            wo.Scope = req.Scope;
            wo.SubCategory = req.SubCategory;
            wo.Priority = req.Priority;
            wo.OperationStatus = WorkOrderOperationStatus.Open;
            wo.BillingStatus = WorkOrderBillingStatus.Unbilled;
            wo.CompanyOid = req.CompanyOid;
            wo.ShipOid = req.ShipOid;
            wo.CrewOid = req.CrewOid;
            wo.FlagCode = req.FlagCode?.Trim().ToUpperInvariant();
            wo.CustomerReference = req.CustomerReference?.Trim();
            wo.TargetDueDate = req.TargetDueDate;
            wo.AssignedUserOid = req.AssignedUserOid;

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

        // 3. Mevcut WorkOrder'a yeni satır (JobItem) ekle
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

        // 4. Operasyon Hattı durum güncelleme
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

        // 5. Account / Billing Hattı durum güncelleme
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
            item.LineNumber = lineNumber;
            item.CatalogItemOid = req.CatalogItemOid;
            item.ServiceCode = req.ServiceCode?.Trim();
            item.ServiceName = req.ServiceName?.Trim();
            item.FlagCode = (req.FlagCode ?? wo.FlagCode)?.Trim().ToUpperInvariant();
            item.Quantity = req.Quantity <= 0 ? 1 : req.Quantity;
            item.UnitSalePrice = req.UnitSalePrice;
            item.SaleCurrency = string.IsNullOrWhiteSpace(req.SaleCurrency) ? "USD" : req.SaleCurrency.Trim().ToUpperInvariant();
            item.BillingStatus = JobItemBillingStatus.Unbilled;
            item.Notes = req.Notes;
            return item;
        }

        private static object MapWorkOrderResponse(JobRequest wo) => new
        {
            oid = wo.Oid,
            refCode = wo.RefCode,
            title = wo.Title,
            notes = wo.Notes,
            scope = wo.Scope,
            subCategory = wo.SubCategory,
            operationStatus = wo.OperationStatus,
            billingStatus = wo.BillingStatus,
            priority = wo.Priority,
            companyOid = wo.CompanyOid,
            shipOid = wo.ShipOid,
            crewOid = wo.CrewOid,
            flagCode = wo.FlagCode,
            customerReference = wo.CustomerReference,
            openedDate = wo.OpenedDate,
            targetDueDate = wo.TargetDueDate,
            completedDate = wo.CompletedDate,
            assignedUserOid = wo.AssignedUserOid,
            items = wo.Items.OrderBy(i => i.LineNumber).Select(MapItemResponse).ToList()
        };

        private static object MapItemResponse(JobItem i) => new
        {
            oid = i.Oid,
            lineNumber = i.LineNumber,
            catalogItemOid = i.CatalogItemOid,
            serviceCode = i.ServiceCode,
            serviceName = i.ServiceName,
            flagCode = i.FlagCode,
            quantity = i.Quantity,
            unitSalePrice = i.UnitSalePrice,
            saleCurrency = i.SaleCurrency,
            billingStatus = i.BillingStatus,
            notes = i.Notes
        };
    }

    public class CreateWorkOrderRequest
    {
        public string Title { get; set; }
        public string Notes { get; set; }
        public WorkOrderScope Scope { get; set; } = WorkOrderScope.Ship;
        public WorkOrderSubCategory SubCategory { get; set; } = WorkOrderSubCategory.Other;
        public WorkOrderPriority Priority { get; set; } = WorkOrderPriority.Normal;
        public Guid? CompanyOid { get; set; }
        public Guid? ShipOid { get; set; }
        public Guid? CrewOid { get; set; }
        public string FlagCode { get; set; }
        public string CustomerReference { get; set; }
        public DateTime? TargetDueDate { get; set; }
        public Guid? AssignedUserOid { get; set; }
        public List<CreateJobItemRequest> Items { get; set; } = new();
    }

    public class CreateJobItemRequest
    {
        public Guid? CatalogItemOid { get; set; }
        public string ServiceCode { get; set; }
        public string ServiceName { get; set; }
        public string FlagCode { get; set; }
        public decimal Quantity { get; set; } = 1;
        public decimal? UnitSalePrice { get; set; }
        public string SaleCurrency { get; set; } = "USD";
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