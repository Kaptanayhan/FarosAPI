using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.COMPANIES.Entities;

namespace FarosAPI.WebApi.Modules.SHIPS.Entities
{
    public class Ship : CoreEntity
    {
        public Ship(Session session) : base(session) { }

        // RefCode otomatik üretilsin (DocumentSequence -> SHP-001...)
        protected override bool ShouldUseDynamicSequence() => true;

        // --- 1. Temel Kimlik ---

        private string _vesselName;
        [Size(150)]
        public string VesselName
        {
            get => _vesselName;
            set => SetPropertyValue(nameof(VesselName), ref _vesselName, value);
        }

        private string _imoNumber;
        [Size(7)]
        [Indexed]
        public string ImoNumber
        {
            get => _imoNumber;
            set => SetPropertyValue(nameof(ImoNumber), ref _imoNumber, value);
        }

        private string _mmsi;
        [Size(9)]
        [Indexed]
        public string MMSI
        {
            get => _mmsi;
            set => SetPropertyValue(nameof(MMSI), ref _mmsi, value);
        }

        private string _callSign;
        [Size(50)]
        public string CallSign
        {
            get => _callSign;
            set => SetPropertyValue(nameof(CallSign), ref _callSign, value);
        }

        // --- 2. Standart Kodlar (React JSON -> CodeSelect) ---

        // React JSON: "BULK", "TANKER", "CONTAINER", "GENERAL_CARGO", "TUG" vb.
        private string _shipTypeCode;
        [Size(50)]
        [Indexed]
        public string ShipTypeCode
        {
            get => _shipTypeCode;
            set => SetPropertyValue(nameof(ShipTypeCode), ref _shipTypeCode, value);
        }

        // React JSON: "ACTIVE", "LAID_UP", "DRYDOCK", "SOLD", "SCRAPPED" vb.
        private string _statusCode;
        [Size(50)]
        [Indexed]
        public string StatusCode
        {
            get => _statusCode;
            set => SetPropertyValue(nameof(StatusCode), ref _statusCode, value);
        }

        // React JSON: "PA", "LR", "MH", "MT", "TR" vb.
        private string _flagCode;
        [Size(10)]
        [Indexed]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        // React JSON: "DNV", "LR", "BV", "ABS", "TL", "RINA", "NK" vb.
        private string _classSocietyCode;
        [Size(50)]
        public string ClassSocietyCode
        {
            get => _classSocietyCode;
            set => SetPropertyValue(nameof(ClassSocietyCode), ref _classSocietyCode, value);
        }

        // --- 3. Teknik Bilgiler ---

        private int? _dwt;
        public int? DWT
        {
            get => _dwt;
            set => SetPropertyValue(nameof(DWT), ref _dwt, value);
        }

        private int? _grt;
        public int? GRT
        {
            get => _grt;
            set => SetPropertyValue(nameof(GRT), ref _grt, value);
        }

        private int? _enginePowerKW;
        public int? EnginePowerKW
        {
            get => _enginePowerKW;
            set => SetPropertyValue(nameof(EnginePowerKW), ref _enginePowerKW, value);
        }

        private decimal? _maxSpeed;
        public decimal? MaxSpeed
        {
            get => _maxSpeed;
            set => SetPropertyValue(nameof(MaxSpeed), ref _maxSpeed, value);
        }

        private decimal? _avgSpeed;
        public decimal? AvgSpeed
        {
            get => _avgSpeed;
            set => SetPropertyValue(nameof(AvgSpeed), ref _avgSpeed, value);
        }

        private string _dimensions;
        [Size(100)]
        public string Dimensions
        {
            get => _dimensions;
            set => SetPropertyValue(nameof(Dimensions), ref _dimensions, value);
        }

        // --- 4. İnşa ve Sicil ---

        private string _portOfRegistry;
        [Size(150)]
        public string PortOfRegistry
        {
            get => _portOfRegistry;
            set => SetPropertyValue(nameof(PortOfRegistry), ref _portOfRegistry, value);
        }

        // React ortak JSON: countries.json ("TR", "KR", "JP", "CN" vb.)
        private string _builtCountryCode;
        [Size(10)]
        public string BuiltCountryCode
        {
            get => _builtCountryCode;
            set => SetPropertyValue(nameof(BuiltCountryCode), ref _builtCountryCode, value);
        }

        private int? _builtYear;
        public int? BuiltYear
        {
            get => _builtYear;
            set => SetPropertyValue(nameof(BuiltYear), ref _builtYear, value);
        }

        // --- 5. Diğer ---

        private string _formerNames;
        [Size(SizeAttribute.Unlimited)]
        public string FormerNames
        {
            get => _formerNames;
            set => SetPropertyValue(nameof(FormerNames), ref _formerNames, value);
        }

        private string _description;
        [Size(SizeAttribute.Unlimited)]
        public string Description
        {
            get => _description;
            set => SetPropertyValue(nameof(Description), ref _description, value);
        }

        // --- 6. Firma İlişkileri ---

        // Yasal armatör / SPV (Company.OwnedShips koleksiyonunun karşı ucu)
        private Company _ownerCompany;
        [Association("OwnerCompany-Ships")]
        public Company OwnerCompany
        {
            get => _ownerCompany;
            set => SetPropertyValue(nameof(OwnerCompany), ref _ownerCompany, value);
        }

        // Teknik / ISM işletmeci (eski ManagementCompany)
        private Company _managerCompany;
        public Company ManagerCompany
        {
            get => _managerCompany;
            set => SetPropertyValue(nameof(ManagerCompany), ref _managerCompany, value);
        }

        // Faturanın kesileceği firma (eski InvoiceCompany; boşsa React/iş kuralı Owner veya Manager'ı kullanır)
        private Company _billingCompany;
        public Company BillingCompany
        {
            get => _billingCompany;
            set => SetPropertyValue(nameof(BillingCompany), ref _billingCompany, value);
        }

        // Holding / grup hesabı bazlı toplu takip ve filtreleme için
        private Company _mainCompany;
        public Company MainCompany
        {
            get => _mainCompany;
            set => SetPropertyValue(nameof(MainCompany), ref _mainCompany, value);
        }

        protected override void OnChanged(string propertyName, object oldValue, object newValue)
        {
            base.OnChanged(propertyName, oldValue, newValue);

            if (IsLoading || IsSaving)
                return;

            // OwnerCompany seçilince MainCompany boşsa otomatik üst gruba (yoksa kendine) bağla
            if (propertyName == nameof(OwnerCompany) && OwnerCompany != null && MainCompany == null)
            {
                MainCompany = OwnerCompany.ParentCompany ?? OwnerCompany;
            }
        }
    }
}