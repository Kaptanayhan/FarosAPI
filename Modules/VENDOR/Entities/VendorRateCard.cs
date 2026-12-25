using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.VENDOR.Entities;
using System;

namespace FarosAPI.WebApi.Modules.VENDORS.Entities
{
    [DefaultClassOptions]
    [Persistent("VendorRateCard")]
    public class VendorRateCard : CoreEntity
    {
        public VendorRateCard(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private Vendor _vendor;
        [Association("Vendor-RateCards")]
        [Indexed]
        public Vendor Vendor
        {
            get => _vendor;
            set => SetPropertyValue(nameof(Vendor), ref _vendor, value);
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
        [Size(200)]
        public string ServiceName
        {
            get => _serviceName;
            set => SetPropertyValue(nameof(ServiceName), ref _serviceName, value);
        }

        private string _flagOrCountryCode;
        [Size(50)]
        public string FlagOrCountryCode
        {
            get => _flagOrCountryCode;
            set => SetPropertyValue(nameof(FlagOrCountryCode), ref _flagOrCountryCode, value);
        }

        private decimal _costAmount;
        public decimal CostAmount
        {
            get => _costAmount;
            set => SetPropertyValue(nameof(CostAmount), ref _costAmount, value);
        }

        private string _currency = "USD";
        [Size(10)]
        public string Currency
        {
            get => _currency;
            set => SetPropertyValue(nameof(Currency), ref _currency, value);
        }

        private int? _leadTimeDays;
        public int? LeadTimeDays
        {
            get => _leadTimeDays;
            set => SetPropertyValue(nameof(LeadTimeDays), ref _leadTimeDays, value);
        }

        private DateTime? _validFrom;
        public DateTime? ValidFrom
        {
            get => _validFrom;
            set => SetPropertyValue(nameof(ValidFrom), ref _validFrom, value);
        }

        private DateTime? _validTo;
        public DateTime? ValidTo
        {
            get => _validTo;
            set => SetPropertyValue(nameof(ValidTo), ref _validTo, value);
        }

        private string _notes;
        [Size(500)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }
    }
}