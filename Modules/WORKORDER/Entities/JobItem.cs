using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.WORKORDER.Entities
{
    [DefaultClassOptions]
    [Persistent("JobItem")]
    public class JobItem : CoreEntity
    {
        public JobItem(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private JobRequest _jobRequest;
        [Association("JobRequest-Items")]
        [Indexed]
        public JobRequest JobRequest
        {
            get => _jobRequest;
            set => SetPropertyValue(nameof(JobRequest), ref _jobRequest, value);
        }

        private Guid? _parentJobItemOid;
        [Indexed]
        public Guid? ParentJobItemOid
        {
            get => _parentJobItemOid;
            set => SetPropertyValue(nameof(ParentJobItemOid), ref _parentJobItemOid, value);
        }

        private JobItemLineKind _lineKind = JobItemLineKind.Main;
        [Indexed]
        public JobItemLineKind LineKind
        {
            get => _lineKind;
            set => SetPropertyValue(nameof(LineKind), ref _lineKind, value);
        }

        private int _lineNumber = 1;
        public int LineNumber
        {
            get => _lineNumber;
            set => SetPropertyValue(nameof(LineNumber), ref _lineNumber, value);
        }

        // Hizmet Kataloğu (CatalogItem) bağı ve snapshot
        private Guid? _catalogItemOid;
        [Indexed]
        public Guid? CatalogItemOid
        {
            get => _catalogItemOid;
            set => SetPropertyValue(nameof(CatalogItemOid), ref _catalogItemOid, value);
        }

        private string _serviceCode;
        [Size(60)]
        [Indexed]
        public string ServiceCode
        {
            get => _serviceCode;
            set => SetPropertyValue(nameof(ServiceCode), ref _serviceCode, value);
        }

        private string _serviceName;
        [Size(250)]
        public string ServiceName
        {
            get => _serviceName;
            set => SetPropertyValue(nameof(ServiceName), ref _serviceName, value);
        }

        private string _categoryCode;
        [Size(50)]
        [Indexed]
        public string CategoryCode
        {
            get => _categoryCode;
            set => SetPropertyValue(nameof(CategoryCode), ref _categoryCode, value);
        }

        // ISO-3 Standart: PAN, TUR, LBR, MHL, MLT, CMR, GEN
        private string _flagCode;
        [Size(10)]
        [Indexed]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        // İlgili hedef kayıt (CrewOid, ShipOid, ShipCertificateOid vb.)
        private Guid? _targetEntityOid;
        [Indexed]
        public Guid? TargetEntityOid
        {
            get => _targetEntityOid;
            set => SetPropertyValue(nameof(TargetEntityOid), ref _targetEntityOid, value);
        }

        private string _targetEntityName;
        [Size(60)]
        public string TargetEntityName
        {
            get => _targetEntityName;
            set => SetPropertyValue(nameof(TargetEntityName), ref _targetEntityName, value);
        }

        private JobItemOperationStatus _operationStatus = JobItemOperationStatus.Open;
        [Indexed]
        public JobItemOperationStatus OperationStatus
        {
            get => _operationStatus;
            set => SetPropertyValue(nameof(OperationStatus), ref _operationStatus, value);
        }

        private JobItemBillingStatus _billingStatus = JobItemBillingStatus.Unbilled;
        [Indexed]
        public JobItemBillingStatus BillingStatus
        {
            get => _billingStatus;
            set => SetPropertyValue(nameof(BillingStatus), ref _billingStatus, value);
        }

        // Tedarikçi & Maliyet Snapshot
        private Guid? _vendorOid;
        [Indexed]
        public Guid? VendorOid
        {
            get => _vendorOid;
            set => SetPropertyValue(nameof(VendorOid), ref _vendorOid, value);
        }

        private Guid? _vendorRateCardOid;
        public Guid? VendorRateCardOid
        {
            get => _vendorRateCardOid;
            set => SetPropertyValue(nameof(VendorRateCardOid), ref _vendorRateCardOid, value);
        }

        private decimal _costAmount;
        public decimal CostAmount
        {
            get => _costAmount;
            set => SetPropertyValue(nameof(CostAmount), ref _costAmount, value);
        }

        private string _costCurrency = "USD";
        [Size(10)]
        public string CostCurrency
        {
            get => _costCurrency;
            set => SetPropertyValue(nameof(CostCurrency), ref _costCurrency, value);
        }

        // Satış Fiyatı & Tekliften Fiyat Kilidi
        private decimal _quantity = 1;
        public decimal Quantity
        {
            get => _quantity;
            set => SetPropertyValue(nameof(Quantity), ref _quantity, value);
        }

        private decimal? _unitSalePrice;
        public decimal? UnitSalePrice
        {
            get => _unitSalePrice;
            set => SetPropertyValue(nameof(UnitSalePrice), ref _unitSalePrice, value);
        }

        private decimal? _lockedUnitPrice;
        public decimal? LockedUnitPrice
        {
            get => _lockedUnitPrice;
            set => SetPropertyValue(nameof(LockedUnitPrice), ref _lockedUnitPrice, value);
        }

        private string _saleCurrency = "USD";
        [Size(10)]
        public string SaleCurrency
        {
            get => _saleCurrency;
            set => SetPropertyValue(nameof(SaleCurrency), ref _saleCurrency, value);
        }

        private decimal? _exchangeRateSnapshot;
        public decimal? ExchangeRateSnapshot
        {
            get => _exchangeRateSnapshot;
            set => SetPropertyValue(nameof(ExchangeRateSnapshot), ref _exchangeRateSnapshot, value);
        }

        private Guid? _sourceQuoteLineOid;
        [Indexed]
        public Guid? SourceQuoteLineOid
        {
            get => _sourceQuoteLineOid;
            set => SetPropertyValue(nameof(SourceQuoteLineOid), ref _sourceQuoteLineOid, value);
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

        private string _notes;
        [Size(1000)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }
    }
}