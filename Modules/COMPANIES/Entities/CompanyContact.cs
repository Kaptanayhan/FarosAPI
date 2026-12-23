using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.COMPANIES.Entities;
[DefaultClassOptions]
public class CompanyContact : CoreEntity
{
    public CompanyContact(Session session) : base(session) { }

    private Company _company;
    [Association("Company-Contacts")]
    public Company Company
    {
        get => _company;
        set => SetPropertyValue(nameof(Company), ref _company, value);
    }

    private string _fullName;
    [Size(150)]
    public string FullName
    {
        get => _fullName;
        set => SetPropertyValue(nameof(FullName), ref _fullName, value);
    }

    // React JSON: "DPA", "SUPERINTENDENT", "CAPTAIN", "CREW_MANAGER", "ACCOUNTING", "DIRECTOR" vb.
    private string _titleCode;
    [Size(50)]
    public string TitleCode
    {
        get => _titleCode;
        set => SetPropertyValue(nameof(TitleCode), ref _titleCode, value);
    }

    // React JSON: "OPERATIONS", "TECHNICAL", "CREWING", "FINANCE", "QHSE", "MANAGEMENT" vb.
    private string _departmentCode;
    [Size(50)]
    public string DepartmentCode
    {
        get => _departmentCode;
        set => SetPropertyValue(nameof(DepartmentCode), ref _departmentCode, value);
    }

    private string _mobilePhone;
    [Size(50)]
    public string MobilePhone
    {
        get => _mobilePhone;
        set => SetPropertyValue(nameof(MobilePhone), ref _mobilePhone, value);
    }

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

    private bool _isPrimary;
    public bool IsPrimary
    {
        get => _isPrimary;
        set => SetPropertyValue(nameof(IsPrimary), ref _isPrimary, value);
    }

    private bool _receivesInvoices;
    public bool ReceivesInvoices
    {
        get => _receivesInvoices;
        set => SetPropertyValue(nameof(ReceivesInvoices), ref _receivesInvoices, value);
    }

    // Contacts kartındaki "Send invitation" / müşteri portalı erişimi için hazırlık
    private bool _hasPortalAccess;
    public bool HasPortalAccess
    {
        get => _hasPortalAccess;
        set => SetPropertyValue(nameof(HasPortalAccess), ref _hasPortalAccess, value);
    }

    private string _notes;
    [Size(500)]
    public string Notes
    {
        get => _notes;
        set => SetPropertyValue(nameof(Notes), ref _notes, value);
    }
    // Faz 5 hatırlatma motoru: süresi yaklaşan sertifika/belge özet mailini alsın mı?
    private bool _receiveExpiryAlerts;
    public bool ReceiveExpiryAlerts
    {
        get => _receiveExpiryAlerts;
        set => SetPropertyValue(nameof(ReceiveExpiryAlerts), ref _receiveExpiryAlerts, value);
    }
}