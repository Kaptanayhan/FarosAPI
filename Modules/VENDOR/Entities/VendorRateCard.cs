using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.CATALOG.Entities;
using FarosAPI.WebApi.Modules.VENDOR.Entities;

namespace FarosAPI.WebApi.Modules.VENDOR.Entities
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

        private CatalogItem _catalogItem;
        [Indexed]
        public CatalogItem CatalogItem
        {
            get => _catalogItem;
            set => SetPropertyValue(nameof(CatalogItem), ref _catalogItem, value);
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

        private string _unitCode = CatalogUnits.Service;
        [Size(30)]
        public string UnitCode
        {
            get => _unitCode;
            set => SetPropertyValue(nameof(UnitCode), ref _unitCode, value);
        }

        private int? _leadTimeDays;
        public int? LeadTimeDays
        {
            get => _leadTimeDays;
            set => SetPropertyValue(nameof(LeadTimeDays), ref _leadTimeDays, value);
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