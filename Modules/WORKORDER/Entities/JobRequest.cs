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

        // 2 Kademeli Sabit Kategori (Yeni Standart)
        private WorkOrderScope _scope = WorkOrderScope.Ship;
        [Indexed]
        [PathField("Ana Kategori")]
        public WorkOrderScope Scope
        {
            get => _scope;
            set => SetPropertyValue(nameof(Scope), ref _scope, value);
        }

        private WorkOrderSubCategory _subCategory = WorkOrderSubCategory.Other;
        [Indexed]
        [PathField("Alt İş Tipi")]
        public WorkOrderSubCategory SubCategory
        {
            get => _subCategory;
            set => SetPropertyValue(nameof(SubCategory), ref _subCategory, value);
        }

        // Geriye dönük uyumluluk için korundu
        private WorkOrderRequestType _requestType = WorkOrderRequestType.ShipCert;
        [Indexed]
        [PathField("İş Tipi")]
        public WorkOrderRequestType RequestType
        {
            get => _requestType;
            set => SetPropertyValue(nameof(RequestType), ref _requestType, value);
        }

        private WorkOrderOriginType _originType = WorkOrderOriginType.Standard;
        [Indexed]
        public WorkOrderOriginType OriginType
        {
            get => _originType;
            set => SetPropertyValue(nameof(OriginType), ref _originType, value);
        }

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

        // Ana İlişkiler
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
        [PathField("Müşteri Referansı")]
        public string CustomerReference
        {
            get => _customerReference;
            set => SetPropertyValue(nameof(CustomerReference), ref _customerReference, value);
        }

        // Tekliften (Quote) dönüşüm izi
        private Guid? _sourceQuoteOid;
        [Indexed]
        public Guid? SourceQuoteOid
        {
            get => _sourceQuoteOid;
            set => SetPropertyValue(nameof(SourceQuoteOid), ref _sourceQuoteOid, value);
        }

        private string _sourceQuoteRefCode;
        [Size(60)]
        public string SourceQuoteRefCode
        {
            get => _sourceQuoteRefCode;
            set => SetPropertyValue(nameof(SourceQuoteRefCode), ref _sourceQuoteRefCode, value);
        }

        // Tarihler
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

        private string _notes;
        [Size(SizeAttribute.Unlimited)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }

        // Alt İş Satırları (JobItem)
        [Association("JobRequest-Items"), DevExpress.Xpo.Aggregated]
        public XPCollection<JobItem> Items => GetCollection<JobItem>(nameof(Items));
    }
}