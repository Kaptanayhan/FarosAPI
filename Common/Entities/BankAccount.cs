using DevExpress.Persistent.Base;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.Common.Entities;

[DefaultClassOptions]
public class BankAccount : CoreEntity
{
    public BankAccount(Session session) : base(session) { }

    protected override bool ShouldUseDynamicSequence() => false;

    private LegalEntity _legalEntity;
    [Association("LegalEntity-BankAccounts")]
    [Indexed]
    public LegalEntity LegalEntity
    {
        get => _legalEntity;
        set => SetPropertyValue(nameof(LegalEntity), ref _legalEntity, value);
    }

    private string _bankName;
    [Size(150)]
    public string BankName
    {
        get => _bankName;
        set => SetPropertyValue(nameof(BankName), ref _bankName, value);
    }

    private string _branchName;
    [Size(150)]
    public string BranchName
    {
        get => _branchName;
        set => SetPropertyValue(nameof(BranchName), ref _branchName, value);
    }

    private string _currencyCode = "USD";
    [Size(10)]
    public string CurrencyCode
    {
        get => _currencyCode;
        set => SetPropertyValue(nameof(CurrencyCode), ref _currencyCode, value);
    }

    private string _iban;
    [Size(64)]
    public string Iban
    {
        get => _iban;
        set => SetPropertyValue(nameof(Iban), ref _iban, value);
    }

    private string _accountNumber;
    [Size(64)]
    public string AccountNumber
    {
        get => _accountNumber;
        set => SetPropertyValue(nameof(AccountNumber), ref _accountNumber, value);
    }

    private string _swiftBic;
    [Size(32)]
    public string SwiftBic
    {
        get => _swiftBic;
        set => SetPropertyValue(nameof(SwiftBic), ref _swiftBic, value);
    }

    private bool _isDefault;
    public bool IsDefault
    {
        get => _isDefault;
        set => SetPropertyValue(nameof(IsDefault), ref _isDefault, value);
    }
}