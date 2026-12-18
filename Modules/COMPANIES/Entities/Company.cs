using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.SHIPS.Entities;
using System;
// ApplicationUser sınıfının bulunduğu namespace'i CoreEntity.cs içindekiyle aynı yap:
// using FarosAPI.WebApi.BusinessObjects;

namespace FarosAPI.WebApi.Modules.COMPANIES.Entities
{
    public class Company : CoreEntity
    {
        public Company(Session session) : base(session) { }

        // RefCode otomatik üretilsin (DocumentSequence -> CMP-001...)
        protected override bool ShouldUseDynamicSequence() => true;

        // --- 1. Kimlik ve Grup Yapısı ---

        private string _legalName;
        [Size(250)]
        public string LegalName
        {
            get => _legalName;
            set => SetPropertyValue(nameof(LegalName), ref _legalName, value);
        }

        private string _tradeName;
        [Size(200)]
        public string TradeName
        {
            get => _tradeName;
            set => SetPropertyValue(nameof(TradeName), ref _tradeName, value);
        }

        private string _shortCode;
        [Size(20)]
        public string ShortCode
        {
            get => _shortCode;
            set => SetPropertyValue(nameof(ShortCode), ref _shortCode, value);
        }

        // React JSON: "ORG" (Kurumsal) | "PERSON" (Bireysel - serbest sörveyör, danışman vb.)
        private string _entityKindCode = "ORG";
        [Size(20)]
        public string EntityKindCode
        {
            get => _entityKindCode;
            set => SetPropertyValue(nameof(EntityKindCode), ref _entityKindCode, value);
        }

        // Denizcilik: 7 haneli IMO Company Number (ISM/DOC ve armatör/işletmeci takibi)
        private string _imoCompanyNumber;
        [Size(20)]
        public string ImoCompanyNumber
        {
            get => _imoCompanyNumber;
            set => SetPropertyValue(nameof(ImoCompanyNumber), ref _imoCompanyNumber, value);
        }

        // Eski sistemdeki IsMainCompany (tenant'ın kendi ana şirketi / grup merkezi)
        private bool _isMainCompany;
        public bool IsMainCompany
        {
            get => _isMainCompany;
            set => SetPropertyValue(nameof(IsMainCompany), ref _isMainCompany, value);
        }

        // SubCompanies tablosunun yerini alan self-reference (Holding -> SPV / Şube)
        private Company _parentCompany;
        [Association("Company-ParentSubCompanies")]
        public Company ParentCompany
        {
            get => _parentCompany;
            set => SetPropertyValue(nameof(ParentCompany), ref _parentCompany, value);
        }

        // Not: Bilerek Aggregated değil; ana firma silinirse alt firmaların verisi uçmasın.
        [Association("Company-ParentSubCompanies")]
        public XPCollection<Company> SubCompanies =>
            GetCollection<Company>(nameof(SubCompanies));

        // --- 2. İş Kolu, Etiket ve Çoklu Rol ---

        // React JSON: "MAIN", "OWNER", "MANAGER", "AGENCY", "CREW_AGENCY", "SHIPYARD", "CLASS", "SUPPLIER" vb.
        private string _companyTypeCode;
        [Size(50)]
        [Indexed]
        public string CompanyTypeCode
        {
            get => _companyTypeCode;
            set => SetPropertyValue(nameof(CompanyTypeCode), ref _companyTypeCode, value);
        }

        // Paneldeki "VIP", "Corporate" gibi gruplar/etiketler (React JSON çoklu seçim: "VIP,PRIORITY")
        private string _groupTags;
        [Size(200)]
        public string GroupTags
        {
            get => _groupTags;
            set => SetPropertyValue(nameof(GroupTags), ref _groupTags, value);
        }

        // Tek firma hem armatör hem müşteri hem işletmeci olabilir; çift kayıt açılmaz
        private bool _isShipOwner;
        public bool IsShipOwner
        {
            get => _isShipOwner;
            set => SetPropertyValue(nameof(IsShipOwner), ref _isShipOwner, value);
        }

        private bool _isShipManager;
        public bool IsShipManager
        {
            get => _isShipManager;
            set => SetPropertyValue(nameof(IsShipManager), ref _isShipManager, value);
        }

        private bool _isCustomer;
        public bool IsCustomer
        {
            get => _isCustomer;
            set => SetPropertyValue(nameof(IsCustomer), ref _isCustomer, value);
        }

        private bool _isSupplier;
        public bool IsSupplier
        {
            get => _isSupplier;
            set => SetPropertyValue(nameof(IsSupplier), ref _isSupplier, value);
        }

        private bool _isCrewAgency;
        public bool IsCrewAgency
        {
            get => _isCrewAgency;
            set => SetPropertyValue(nameof(IsCrewAgency), ref _isCrewAgency, value);
        }

        // --- 3. Hesap Yönetimi ve Tercihler (Panel sağ kart & Profile) ---

        // Client Info kartındaki ana sorumlu kişi (çoklu yönetici için aşağıdaki CompanyManager önerisine bak)
        private ApplicationUser _accountManager;
        public ApplicationUser AccountManager
        {
            get => _accountManager;
            set => SetPropertyValue(nameof(AccountManager), ref _accountManager, value);
        }

        // React JSON: "TR", "EN" vb.
        private string _defaultLanguageCode;
        [Size(10)]
        public string DefaultLanguageCode
        {
            get => _defaultLanguageCode;
            set => SetPropertyValue(nameof(DefaultLanguageCode), ref _defaultLanguageCode, value);
        }

        // Müşteri/sözleşme başlangıç tarihi (Client Info kartındaki tarih)
        private DateTime? _clientSinceDate;
        public DateTime? ClientSinceDate
        {
            get => _clientSinceDate;
            set => SetPropertyValue(nameof(ClientSinceDate), ref _clientSinceDate, value);
        }

        // --- 4. Vergi ve Fatura Bilgileri ---

        private string _taxOffice;
        [Size(150)]
        public string TaxOffice
        {
            get => _taxOffice;
            set => SetPropertyValue(nameof(TaxOffice), ref _taxOffice, value);
        }

        // VKN / TCKN / VAT / EORI
        private string _taxNumber;
        [Size(50)]
        [Indexed]
        public string TaxNumber
        {
            get => _taxNumber;
            set => SetPropertyValue(nameof(TaxNumber), ref _taxNumber, value);
        }

        // React JSON: "USD", "EUR", "TRY"
        private string _defaultCurrencyCode;
        [Size(10)]
        public string DefaultCurrencyCode
        {
            get => _defaultCurrencyCode;
            set => SetPropertyValue(nameof(DefaultCurrencyCode), ref _defaultCurrencyCode, value);
        }

        private int _paymentTermDays;
        public int PaymentTermDays
        {
            get => _paymentTermDays;
            set => SetPropertyValue(nameof(PaymentTermDays), ref _paymentTermDays, value);
        }

        private bool _isEInvoiceUser;
        public bool IsEInvoiceUser
        {
            get => _isEInvoiceUser;
            set => SetPropertyValue(nameof(IsEInvoiceUser), ref _isEInvoiceUser, value);
        }

        private string _eInvoiceAlias;
        [Size(150)]
        public string EInvoiceAlias
        {
            get => _eInvoiceAlias;
            set => SetPropertyValue(nameof(EInvoiceAlias), ref _eInvoiceAlias, value);
        }

        private string _billingEmail;
        [Size(200)]
        public string BillingEmail
        {
            get => _billingEmail;
            set => SetPropertyValue(nameof(BillingEmail), ref _billingEmail, value);
        }

        // Profile sekmesindeki: "Fatura/teklif/ödeme belgelerinde ana kişi adını göster"
        private bool _showPrimaryContactOnDocs;
        public bool ShowPrimaryContactOnDocs
        {
            get => _showPrimaryContactOnDocs;
            set => SetPropertyValue(nameof(ShowPrimaryContactOnDocs), ref _showPrimaryContactOnDocs, value);
        }

        // --- 5. Ana İletişim ve Adres (Harita dahil) ---

        private string _phone;
        [Size(50)]
        public string Phone
        {
            get => _phone;
            set => SetPropertyValue(nameof(Phone), ref _phone, value);
        }

        private string _email;
        [Size(200)]
        public string Email
        {
            get => _email;
            set => SetPropertyValue(nameof(Email), ref _email, value);
        }

        private string _website;
        [Size(200)]
        public string Website
        {
            get => _website;
            set => SetPropertyValue(nameof(Website), ref _website, value);
        }

        private string _address;
        [Size(500)]
        public string Address
        {
            get => _address;
            set => SetPropertyValue(nameof(Address), ref _address, value);
        }

        private string _city;
        [Size(100)]
        public string City
        {
            get => _city;
            set => SetPropertyValue(nameof(City), ref _city, value);
        }

        private string _state;
        [Size(100)]
        public string State
        {
            get => _state;
            set => SetPropertyValue(nameof(State), ref _state, value);
        }

        private string _postalCode;
        [Size(20)]
        public string PostalCode
        {
            get => _postalCode;
            set => SetPropertyValue(nameof(PostalCode), ref _postalCode, value);
        }

        // React JSON: "TR", "GR", "SG", "PA", "MH" vb.
        private string _countryCode;
        [Size(10)]
        public string CountryCode
        {
            get => _countryCode;
            set => SetPropertyValue(nameof(CountryCode), ref _countryCode, value);
        }

        // Sidebar'daki Map sekmesi için opsiyonel koordinat
        private double? _latitude;
        public double? Latitude
        {
            get => _latitude;
            set => SetPropertyValue(nameof(Latitude), ref _latitude, value);
        }

        private double? _longitude;
        public double? Longitude
        {
            get => _longitude;
            set => SetPropertyValue(nameof(Longitude), ref _longitude, value);
        }

        // --- 6. Alt Koleksiyonlar ---

        [Association("Company-Contacts"), Aggregated]
        public XPCollection<CompanyContact> Contacts =>
            GetCollection<CompanyContact>(nameof(Contacts));

        // Ship.cs hazır olduğunda açılacak (OwnerCompany / ManagerCompany / BillingCompany ayrımıyla):
        // [Association("OwnerCompany-Ships")]
        // public XPCollection<Ship> OwnedShips => GetCollection<Ship>(nameof(OwnedShips));

        protected override void OnChanged(string propertyName, object oldValue, object newValue)
        {
            base.OnChanged(propertyName, oldValue, newValue);

            if (!IsLoading && !IsSaving && propertyName == nameof(IsMainCompany) && IsMainCompany)
            {
                CompanyTypeCode = "MAIN";
            }
        }
        // --- 7. Reletions ---

        [Association("OwnerCompany-Ships")]
        public XPCollection<Ship> OwnedShips => GetCollection<Ship>(nameof(OwnedShips));
    }
}