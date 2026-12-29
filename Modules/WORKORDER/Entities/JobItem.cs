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

        private int _lineNumber = 1;
        public int LineNumber
        {
            get => _lineNumber;
            set => SetPropertyValue(nameof(LineNumber), ref _lineNumber, value);
        }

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

        private string _flagCode;
        [Size(10)]
        [Indexed]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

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

        private string _saleCurrency = "USD";
        [Size(10)]
        public string SaleCurrency
        {
            get => _saleCurrency;
            set => SetPropertyValue(nameof(SaleCurrency), ref _saleCurrency, value);
        }

        // Fatura satırına eklendi mi? (Beklemede / Eklendi)
        private JobItemBillingStatus _billingStatus = JobItemBillingStatus.Unbilled;
        [Indexed]
        public JobItemBillingStatus BillingStatus
        {
            get => _billingStatus;
            set => SetPropertyValue(nameof(BillingStatus), ref _billingStatus, value);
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