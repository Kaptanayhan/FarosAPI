using DevExpress.Persistent.Base;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.Common.Entities;

[DefaultClassOptions]
[NavigationItem("Ayarlar")]
public class LegalEntity : CoreEntity
{
    public LegalEntity(Session session) : base(session) { }

    protected override bool ShouldUseDynamicSequence() => false;

    private string _legalName;
    [Size(250)]
    [Indexed]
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

    private string _taxOffice;
    [Size(120)]
    public string TaxOffice
    {
        get => _taxOffice;
        set => SetPropertyValue(nameof(TaxOffice), ref _taxOffice, value);
    }

    private string _taxNumber;
    [Size(50)]
    [Indexed]
    public string TaxNumber
    {
        get => _taxNumber;
        set => SetPropertyValue(nameof(TaxNumber), ref _taxNumber, value);
    }

    private string _mersisNumber;
    [Size(50)]
    public string MersisNumber
    {
        get => _mersisNumber;
        set => SetPropertyValue(nameof(MersisNumber), ref _mersisNumber, value);
    }

    private string _countryCode;
    [Size(10)]
    public string CountryCode
    {
        get => _countryCode;
        set => SetPropertyValue(nameof(CountryCode), ref _countryCode, value);
    }

    private string _city;
    [Size(100)]
    public string City
    {
        get => _city;
        set => SetPropertyValue(nameof(City), ref _city, value);
    }

    private string _address;
    [Size(500)]
    public string Address
    {
        get => _address;
        set => SetPropertyValue(nameof(Address), ref _address, value);
    }

    private string _phone;
    [Size(50)]
    public string Phone
    {
        get => _phone;
        set => SetPropertyValue(nameof(Phone), ref _phone, value);
    }

    private string _email;
    [Size(150)]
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

    private string _defaultCurrencyCode = "USD";
    [Size(10)]
    public string DefaultCurrencyCode
    {
        get => _defaultCurrencyCode;
        set => SetPropertyValue(nameof(DefaultCurrencyCode), ref _defaultCurrencyCode, value);
    }

    private bool _isDefault;
    public bool IsDefault
    {
        get => _isDefault;
        set => SetPropertyValue(nameof(IsDefault), ref _isDefault, value);
    }

    private string _logoDriveFileId;
    [Size(200)]
    public string LogoDriveFileId
    {
        get => _logoDriveFileId;
        set => SetPropertyValue(nameof(LogoDriveFileId), ref _logoDriveFileId, value);
    }

    private string _logoDataUrl;
    [Size(SizeAttribute.Unlimited)]
    public string LogoDataUrl
    {
        get => _logoDataUrl;
        set => SetPropertyValue(nameof(LogoDataUrl), ref _logoDataUrl, value);
    }

    private string _invoiceFooterNote;
    [Size(SizeAttribute.Unlimited)]
    public string InvoiceFooterNote
    {
        get => _invoiceFooterNote;
        set => SetPropertyValue(nameof(InvoiceFooterNote), ref _invoiceFooterNote, value);
    }

    [Association("LegalEntity-BankAccounts"), Aggregated]
    public XPCollection<BankAccount> BankAccounts => GetCollection<BankAccount>(nameof(BankAccounts));
}