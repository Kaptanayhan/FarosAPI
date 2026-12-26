using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.CATALOG.Entities
{
    public static class CatalogCategories
    {
        public const string Endorsement = "ENDORSEMENT";
        public const string FlagCert = "FLAG_CERT";
        public const string FlagOther = "FLAG_OTHER";
        public const string ClassServices = "CLASS_SERVICES";
        public const string CrewStcw = "CREW_STCW";
        public const string OffshoreCorp = "OFFSHORE_CORP";
        public const string MiscFees = "MISC_FEES";
    }

    public static class CatalogUnits
    {
        public const string Service = "SERVICE";         // Tekil hizmet
        public const string PerPerson = "PER_PERSON";    // Kişi başı
        public const string PerCert = "PER_CERT";        // Belge/Sertifika başı
        public const string PerVessel = "PER_VESSEL";    // Gemi başı
        public const string PerDay = "PER_DAY";          // Günlük
        public const string FixedFee = "FIXED_FEE";      // Sabit harç / masraf
    }

    [DefaultClassOptions]
    [Persistent("CatalogItem")]
    public class CatalogItem : CoreEntity
    {
        public CatalogItem(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private string _code;
        [Size(60)]
        [Indexed("GCRecord", Unique = true)]
        public string Code
        {
            get => _code;
            set => SetPropertyValue(nameof(Code), ref _code, value);
        }

        private string _name;
        [Size(200)]
        public string Name
        {
            get => _name;
            set => SetPropertyValue(nameof(Name), ref _name, value);
        }

        // CatalogCategories sabitlerinden biri
        private string _categoryCode;
        [Size(50)]
        [Indexed]
        public string CategoryCode
        {
            get => _categoryCode;
            set => SetPropertyValue(nameof(CategoryCode), ref _categoryCode, value);
        }

        // PAN, CMR, LBR, MHL, MLT, TR, BVI vb. (Bayrak / Ülke kodu)
        private string _flagCode;
        [Size(10)]
        [Indexed]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        // CatalogUnits sabitlerinden biri (SERVICE, PER_PERSON, PER_CERT, PER_VESSEL, PER_DAY, FIXED_FEE)
        private string _unitCode = CatalogUnits.Service;
        [Size(30)]
        public string UnitCode
        {
            get => _unitCode;
            set => SetPropertyValue(nameof(UnitCode), ref _unitCode, value);
        }

        // Resmi bayrak harcı / masraf mı? (Faturada hizmet bedelinden ayırmak için)
        private bool _isOfficialFee;
        public bool IsOfficialFee
        {
            get => _isOfficialFee;
            set => SetPropertyValue(nameof(IsOfficialFee), ref _isOfficialFee, value);
        }

        // Müşteriye standart satış fiyatı (Opsiyonel)
        private decimal? _defaultSalePrice;
        public decimal? DefaultSalePrice
        {
            get => _defaultSalePrice;
            set => SetPropertyValue(nameof(DefaultSalePrice), ref _defaultSalePrice, value);
        }

        private string _defaultCurrency = "USD";
        [Size(10)]
        public string DefaultCurrency
        {
            get => _defaultCurrency;
            set => SetPropertyValue(nameof(DefaultCurrency), ref _defaultCurrency, value);
        }

        private string _description;
        [Size(500)]
        public string Description
        {
            get => _description;
            set => SetPropertyValue(nameof(Description), ref _description, value);
        }
    }
}