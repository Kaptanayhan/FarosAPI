using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects.Attributes;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.WORKORDER.Entities
{
    [DefaultClassOptions]
    [Persistent("JobRequest")]
    [FolderEnabled("WorkOrder / İş Emri")]
    [RefCodeConfig(
        DefaultPrefixTemplate = "WO",
        DefaultSuffixTemplate = "",
        DefaultNumberPadding = 5,
        DynamicPrefixField = "",
        DynamicSuffixField = ""
    )]
    public class JobRequest : CoreEntity
    {
        public JobRequest(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => true;

        [NonPersistent]
        [PathField("WorkOrder Ref Code")]
        public string WorkOrderRefCode => RefCode;

        private string _title;
        [Size(250)]
        [PathField("İş Emri Başlığı")]
        public string Title
        {
            get => _title;
            set => SetPropertyValue(nameof(Title), ref _title, value);
        }

        // Rehber / Instructions / Description
        private string _notes;
        [Size(SizeAttribute.Unlimited)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }

        // 2 Kademeli Sabit Kategori
        private WorkOrderScope _scope = WorkOrderScope.Ship;
        [Indexed]
        public WorkOrderScope Scope
        {
            get => _scope;
            set => SetPropertyValue(nameof(Scope), ref _scope, value);
        }

        private WorkOrderSubCategory _subCategory = WorkOrderSubCategory.Other;
        [Indexed]
        public WorkOrderSubCategory SubCategory
        {
            get => _subCategory;
            set => SetPropertyValue(nameof(SubCategory), ref _subCategory, value);
        }

        // Durumlar
        private WorkOrderOperationStatus _operationStatus = WorkOrderOperationStatus.Open;
        [Indexed]
        public WorkOrderOperationStatus OperationStatus
        {
            get => _operationStatus;
            set => SetPropertyValue(nameof(OperationStatus), ref _operationStatus, value);
        }

        private WorkOrderBillingStatus _billingStatus = WorkOrderBillingStatus.Unbilled;
        [Indexed]
        public WorkOrderBillingStatus BillingStatus
        {
            get => _billingStatus;
            set => SetPropertyValue(nameof(BillingStatus), ref _billingStatus, value);
        }

        private WorkOrderPriority _priority = WorkOrderPriority.Normal;
        public WorkOrderPriority Priority
        {
            get => _priority;
            set => SetPropertyValue(nameof(Priority), ref _priority, value);
        }

        // İlişkili Kayıt (Company altında yaşar; Ship / Crew opsiyonel)
        private Guid? _companyOid;
        [Indexed]
        public Guid? CompanyOid
        {
            get => _companyOid;
            set => SetPropertyValue(nameof(CompanyOid), ref _companyOid, value);
        }

        private Guid? _shipOid;
        [Indexed]
        public Guid? ShipOid
        {
            get => _shipOid;
            set => SetPropertyValue(nameof(ShipOid), ref _shipOid, value);
        }

        private Guid? _crewOid;
        [Indexed]
        public Guid? CrewOid
        {
            get => _crewOid;
            set => SetPropertyValue(nameof(CrewOid), ref _crewOid, value);
        }

        // ISO-3 Standart: PAN, TUR, LBR, MHL, MLT, CMR, GEN
        private string _flagCode;
        [Size(10)]
        [Indexed]
        [PathField("Bayrak Kodu")]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        private string _customerReference;
        [Size(100)]
        public string CustomerReference
        {
            get => _customerReference;
            set => SetPropertyValue(nameof(CustomerReference), ref _customerReference, value);
        }

        // Tarihler & Atama
        private DateTime _openedDate = DateTime.UtcNow;
        public DateTime OpenedDate
        {
            get => _openedDate;
            set => SetPropertyValue(nameof(OpenedDate), ref _openedDate, value);
        }

        private DateTime? _targetDueDate;
        public DateTime? TargetDueDate
        {
            get => _targetDueDate;
            set => SetPropertyValue(nameof(TargetDueDate), ref _targetDueDate, value);
        }

        private DateTime? _completedDate;
        public DateTime? CompletedDate
        {
            get => _completedDate;
            set => SetPropertyValue(nameof(CompletedDate), ref _completedDate, value);
        }

        private Guid? _assignedUserOid;
        [Indexed]
        public Guid? AssignedUserOid
        {
            get => _assignedUserOid;
            set => SetPropertyValue(nameof(AssignedUserOid), ref _assignedUserOid, value);
        }

        [Association("JobRequest-Items"), DevExpress.Xpo.Aggregated]
        public XPCollection<JobItem> Items => GetCollection<JobItem>(nameof(Items));
    }
}