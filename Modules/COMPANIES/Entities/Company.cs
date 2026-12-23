using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.SHIPS.Entities;
using System;
using System.Collections.Generic;

namespace FarosAPI.WebApi.Modules.COMPANIES.Entities;

[DefaultClassOptions]
[RefCodeConfig(
    DefaultPrefixTemplate = "CMP",
    DefaultSuffixTemplate = "",
    DefaultNumberPadding = 5,
    DynamicPrefixField = "",
    DynamicSuffixField = ""
)]
public class Company : CoreEntity
{
    public Company(Session session) : base(session) { }

    // RefCode otomatik üretilsin (DocumentSequence -> CMP-00001...)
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

    // React JSON: "ORG" (Kurumsal) | "PERSON" (Bireysel)
    private string _entityKindCode = "ORG";
    [Size(20)]
    public string EntityKindCode
    {
        get => _entityKindCode;
        set => SetPropertyValue(nameof(EntityKindCode), ref _entityKindCode, value);
    }

    // Denizcilik: 7 haneli IMO Company Number
    private string _imoCompanyNumber;
    [Size(20)]
    public string ImoCompanyNumber
    {
        get => _imoCompanyNumber;
        set => SetPropertyValue(nameof(ImoCompanyNumber), ref _imoCompanyNumber, value);
    }

    // Ticaret sicil / tescil numarası (Panama, Marshall Islands, MERSIS vb.)
    private string _registrationNumber;
    [Size(80)]
    public string RegistrationNumber
    {
        get => _registrationNumber;
        set => SetPropertyValue(nameof(RegistrationNumber), ref _registrationNumber, value);
    }

    // Tenant'ın kendi ana şirketi (müşteri gruplarında ParentCompany null/dolu bağı kullanılır)
    private bool _isMainCompany;
    public bool IsMainCompany
    {
        get => _isMainCompany;
        set => SetPropertyValue(nameof(IsMainCompany), ref _isMainCompany, value);
    }

    // Holding / Grup -> Alt Firma / SPV self-reference bağı
    private Company _parentCompany;
    [Association("Company-ParentSubCompanies")]
    public Company ParentCompany
    {
        get => _parentCompany;
        set => SetPropertyValue(nameof(ParentCompany), ref _parentCompany, value);
    }

    // Bilerek Aggregated değil; ana firma silinirse alt firmaların verisi uçmasın
    [Association("Company-ParentSubCompanies")]
    public XPCollection<Company> SubCompanies =>
        GetCollection<Company>(nameof(SubCompanies));

    // --- 2. İş Kolu, Etiket (Grup) ve Çoklu Rol ---

    // React JSON: "MAIN", "OWNER", "MANAGER", "AGENCY", "CREW_AGENCY", "SHIPYARD", "CLASS", "SUPPLIER", "SPV" vb.
    private string _companyTypeCode;
    [Size(50)]
    [Indexed]
    public string CompanyTypeCode
    {
        get => _companyTypeCode;
        set => SetPropertyValue(nameof(CompanyTypeCode), ref _companyTypeCode, value);
    }

    // Esnek gruplar / toplu mail etiketleri (ör. "VIP,TR_OWNERS,GR_MANAGERS")
    private string _groupTags;
    [Size(500)]
    public string GroupTags
    {
        get => _groupTags;
        set => SetPropertyValue(nameof(GroupTags), ref _groupTags, value);
    }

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

    private bool _isAgent;
    public bool IsAgent
    {
        get => _isAgent;
        set => SetPropertyValue(nameof(IsAgent), ref _isAgent, value);
    }

    private bool _isSpv;
    public bool IsSpv
    {
        get => _isSpv;
        set => SetPropertyValue(nameof(IsSpv), ref _isSpv, value);
    }

    // --- 3. Hesap Yönetimi, Hatırlatma ve Tercihler ---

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

    private DateTime? _clientSinceDate;
    public DateTime? ClientSinceDate
    {
        get => _clientSinceDate;
        set => SetPropertyValue(nameof(ClientSinceDate), ref _clientSinceDate, value);
    }

    // Faz 5 hatırlatma motoru: firma bazlı otomatik süre uyarısı şalteri
    private bool _sendExpiryReminders = true;
    public bool SendExpiryReminders
    {
        get => _sendExpiryReminders;
        set => SetPropertyValue(nameof(SendExpiryReminders), ref _sendExpiryReminders, value);
    }

    // Kart üstünde sabit operasyon / muhasebe uyarısı
    private string _internalNotes;
    [Size(1000)]
    public string InternalNotes
    {
        get => _internalNotes;
        set => SetPropertyValue(nameof(InternalNotes), ref _internalNotes, value);
    }

    // CoreEntity.cs içinde DriveFolderId zaten yoksa yorum satırından çıkar:
    // private string _driveFolderId;
    // [Size(128)]
    // public string DriveFolderId
    // {
    //     get => _driveFolderId;
    //     set => SetPropertyValue(nameof(DriveFolderId), ref _driveFolderId, value);
    // }

    // --- 4. Vergi ve Fatura Bilgileri ---

    private string _taxOffice;
    [Size(150)]
    public string TaxOffice
    {
        get => _taxOffice;
        set => SetPropertyValue(nameof(TaxOffice), ref _taxOffice, value);
    }

    // VKN / TCKN / EORI
    private string _taxNumber;
    [Size(50)]
    [Indexed]
    public string TaxNumber
    {
        get => _taxNumber;
        set => SetPropertyValue(nameof(TaxNumber), ref _taxNumber, value);
    }

    // AB / yurtdışı VAT numarası
    private string _vatNumber;
    [Size(50)]
    [Indexed]
    public string VatNumber
    {
        get => _vatNumber;
        set => SetPropertyValue(nameof(VatNumber), ref _vatNumber, value);
    }

    private bool _isVatExempt;
    public bool IsVatExempt
    {
        get => _isVatExempt;
        set => SetPropertyValue(nameof(IsVatExempt), ref _isVatExempt, value);
    }

    // Alt SPV işlerinde faturanın varsayılan olarak kesileceği firma
    private Company _defaultBillToCompany;
    public Company DefaultBillToCompany
    {
        get => _defaultBillToCompany;
        set => SetPropertyValue(nameof(DefaultBillToCompany), ref _defaultBillToCompany, value);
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

    private bool _showPrimaryContactOnDocs;
    public bool ShowPrimaryContactOnDocs
    {
        get => _showPrimaryContactOnDocs;
        set => SetPropertyValue(nameof(ShowPrimaryContactOnDocs), ref _showPrimaryContactOnDocs, value);
    }

    // --- 5. Ana İletişim ve Fatura/Kayıtlı Adres (Harita dahil) ---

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

    // --- 6. Kurye / Shipping Adresi (opsiyonel) ---

    private string _courierAddress;
    [Size(500)]
    public string CourierAddress
    {
        get => _courierAddress;
        set => SetPropertyValue(nameof(CourierAddress), ref _courierAddress, value);
    }

    private string _courierCity;
    [Size(100)]
    public string CourierCity
    {
        get => _courierCity;
        set => SetPropertyValue(nameof(CourierCity), ref _courierCity, value);
    }

    private string _courierState;
    [Size(100)]
    public string CourierState
    {
        get => _courierState;
        set => SetPropertyValue(nameof(CourierState), ref _courierState, value);
    }

    private string _courierPostalCode;
    [Size(20)]
    public string CourierPostalCode
    {
        get => _courierPostalCode;
        set => SetPropertyValue(nameof(CourierPostalCode), ref _courierPostalCode, value);
    }

    private string _courierCountryCode;
    [Size(10)]
    public string CourierCountryCode
    {
        get => _courierCountryCode;
        set => SetPropertyValue(nameof(CourierCountryCode), ref _courierCountryCode, value);
    }

    private string _courierAttentionTo;
    [Size(150)]
    public string CourierAttentionTo
    {
        get => _courierAttentionTo;
        set => SetPropertyValue(nameof(CourierAttentionTo), ref _courierAttentionTo, value);
    }

    private string _courierPhone;
    [Size(50)]
    public string CourierPhone
    {
        get => _courierPhone;
        set => SetPropertyValue(nameof(CourierPhone), ref _courierPhone, value);
    }

    // --- 7. Alt Koleksiyonlar ve İlişkiler ---

    [Association("Company-Contacts"), Aggregated]
    public XPCollection<CompanyContact> Contacts =>
        GetCollection<CompanyContact>(nameof(Contacts));

    [Association("OwnerCompany-Ships")]
    public XPCollection<Ship> OwnedShips =>
        GetCollection<Ship>(nameof(OwnedShips));

    // --- 8. İş Kuralları ve Korumalar ---

    protected override void OnChanged(string propertyName, object oldValue, object newValue)
    {
        base.OnChanged(propertyName, oldValue, newValue);

        if (!IsLoading && !IsSaving && propertyName == nameof(IsMainCompany) && IsMainCompany)
        {
            CompanyTypeCode = "MAIN";
        }
    }

    // Döngüsel üst-alt firma koruması (A -> A veya A -> B -> A zincirini engeller)
    protected override void OnSaving()
    {
        base.OnSaving();

        if (IsDeleted || ParentCompany == null)
            return;

        if (IsSameCompany(ParentCompany, this))
            throw new InvalidOperationException("Bir firma kendisinin üst firması olamaz.");

        var visited = new HashSet<Company>(ReferenceEqualityComparer.Instance) { this };
        var current = ParentCompany;
        int depth = 0;

        while (current != null)
        {
            if (depth++ >= 25)
                throw new InvalidOperationException("Firma hiyerarşisi en fazla 25 seviye derinliğinde olabilir.");

            if (IsSameCompany(current, this) || !visited.Add(current))
                throw new InvalidOperationException("Firma hiyerarşisinde döngüsel üst-alt firma bağlantısı oluşturulamaz.");

            current = current.ParentCompany;
        }
    }

    private bool IsSameCompany(Company a, Company b)
    {
        if (ReferenceEquals(a, b))
            return true;

        if (Session.IsNewObject(a) || Session.IsNewObject(b))
            return false;

        return Equals(Session.GetKeyValue(a), Session.GetKeyValue(b));
    }
}