using DevExpress.ExpressApp;
using DevExpress.Persistent.Base;
using DevExpress.Persistent.Validation;
using DevExpress.Xpo;
using DevExpress.Xpo.Metadata;
using FarosAPI.WebApi.Common.Attributes;
using System;
using System.Linq;

namespace FarosAPI.WebApi.Common.Entities;
[DefaultClassOptions]
public class DocumentSequence : CoreEntity
{
    public DocumentSequence(Session session) : base(session) { }

    // ==========================================
    // 1. TANIM & HEDEF TABLO
    // ==========================================
    private string _sequenceName;
    [Size(200)]
    [RuleRequiredField("DocumentSequence_NameRequired", DefaultContexts.Save,
        CustomMessageTemplate = "Numaratör tanım adı zorunludur.")]
    public string SequenceName
    {
        get => _sequenceName;
        set => SetPropertyValue(nameof(SequenceName), ref _sequenceName, value);
    }

    // Örn: "Ship", "Invoice", "Certificate" (farklı modüllerde aynı sınıf adı olursa FullName kullan)
    private string _targetTypeName;
    [Size(200)]
    [Indexed("GCRecord", Unique = true)]
    [RuleRequiredField("DocumentSequence_TargetTypeRequired", DefaultContexts.Save,
        CustomMessageTemplate = "Hedef tablo adı (TargetTypeName) zorunludur.")]
    [RuleUniqueValue("DocumentSequence_UniqueTargetType", DefaultContexts.Save,
        CustomMessageTemplate = "Bu tablo için zaten bir numaratör tanımı var! Mevcut kaydı düzenleyiniz.")]
    public string TargetTypeName
    {
        get => _targetTypeName;
        set => SetPropertyValue(nameof(TargetTypeName), ref _targetTypeName, value);
    }

    // Sabit: RefCode
    private string _targetProperty;
    [Size(100)]
    [RuleRequiredField("DocumentSequence_TargetPropertyRequired", DefaultContexts.Save,
        CustomMessageTemplate = "Hedef kolon adı (TargetProperty) zorunludur.")]
    public string TargetProperty
    {
        get => _targetProperty;
        set => SetPropertyValue(nameof(TargetProperty), ref _targetProperty, value);
    }

    // ==========================================
    // 2. SAYAÇ & FORMAT AYARLARI
    // ==========================================
    private int _currentNumber;
    public int CurrentNumber
    {
        get => _currentNumber;
        set => SetPropertyValue(nameof(CurrentNumber), ref _currentNumber, value);
    }

    private int _numberPadding;
    public int NumberPadding
    {
        get => _numberPadding;
        set => SetPropertyValue(nameof(NumberPadding), ref _numberPadding, value);
    }

    private bool _includeYear;
    public bool IncludeYear
    {
        get => _includeYear;
        set => SetPropertyValue(nameof(IncludeYear), ref _includeYear, value);
    }

    private bool _resetYearly;
    public bool ResetYearly
    {
        get => _resetYearly;
        set => SetPropertyValue(nameof(ResetYearly), ref _resetYearly, value);
    }

    private int? _lastResetYear;
    public int? LastResetYear
    {
        get => _lastResetYear;
        set => SetPropertyValue(nameof(LastResetYear), ref _lastResetYear, value);
    }

    private bool _yearAfterNumber;
    public bool YearAfterNumber
    {
        get => _yearAfterNumber;
        set => SetPropertyValue(nameof(YearAfterNumber), ref _yearAfterNumber, value);
    }

    private string _prefixTemplate;
    [Size(100)]
    public string PrefixTemplate
    {
        get => _prefixTemplate;
        set => SetPropertyValue(nameof(PrefixTemplate), ref _prefixTemplate, value);
    }

    private string _suffixTemplate;
    [Size(100)]
    public string SuffixTemplate
    {
        get => _suffixTemplate;
        set => SetPropertyValue(nameof(SuffixTemplate), ref _suffixTemplate, value);
    }

    private bool _wrapSuffixInParentheses;
    public bool WrapSuffixInParentheses
    {
        get => _wrapSuffixInParentheses;
        set => SetPropertyValue(nameof(WrapSuffixInParentheses), ref _wrapSuffixInParentheses, value);
    }

    // ==========================================
    // 3. DİNAMİK ÖNEK & SONEK ALANLARI
    // ==========================================
    // İlişkili nesne alanı desteklenir: örn. "City.Code" veya "Status"
    private string _dynamicPrefixField;
    [Size(150)]
    public string DynamicPrefixField
    {
        get => _dynamicPrefixField;
        set => SetPropertyValue(nameof(DynamicPrefixField), ref _dynamicPrefixField, value);
    }

    private string _dynamicSuffixField;
    [Size(150)]
    public string DynamicSuffixField
    {
        get => _dynamicSuffixField;
        set => SetPropertyValue(nameof(DynamicSuffixField), ref _dynamicSuffixField, value);
    }

    private SecurityHashLength _securityHashLength;
    public SecurityHashLength SecurityHashLength
    {
        get => _securityHashLength;
        set => SetPropertyValue(nameof(SecurityHashLength), ref _securityHashLength, value);
    }

    public override void AfterConstruction()
    {
        base.AfterConstruction();
        TargetProperty = RefCodeConfigResolver.TargetPropertyName;
        CurrentNumber = 1;
        NumberPadding = 5;
        IncludeYear = true;
        ResetYearly = false;
        LastResetYear = DateTime.UtcNow.Year;
        WrapSuffixInParentheses = true;
        SecurityHashLength = SecurityHashLength.None;
    }

    protected override void OnSaving()
    {
        if (!IsDeleted)
            ValidateRefCodeConfiguration();

        base.OnSaving();
    }

    private void ValidateRefCodeConfiguration()
    {
        if (CurrentNumber < 0)
            throw new UserFriendlyException("Sayaç değeri (CurrentNumber) 0'dan küçük olamaz.");

        if (NumberPadding < 0 || NumberPadding > 20)
            throw new UserFriendlyException("Basamak sayısı (NumberPadding) 0 ile 20 arasında olmalıdır.");

        if (!Enum.IsDefined(typeof(SecurityHashLength), SecurityHashLength))
            throw new UserFriendlyException("Geçersiz SecurityHashLength değeri.");

        if (string.IsNullOrWhiteSpace(TargetTypeName) || string.IsNullOrWhiteSpace(TargetProperty))
            return;

        if (!string.Equals(TargetProperty, RefCodeConfigResolver.TargetPropertyName, StringComparison.Ordinal))
            throw new UserFriendlyException(
                $"TargetProperty yalnızca '{RefCodeConfigResolver.TargetPropertyName}' olabilir.");

        var configuredClasses = Session.Dictionary.Classes
            .Cast<XPClassInfo>()
            .Where(c =>
                c.IsPersistent
                && !c.IsAbstract
                && c.ClassType != null
                && RefCodeConfigResolver.IsConfiguredEntity(c.ClassType))
            .ToList();

        var configuredTypes = configuredClasses.Select(c => c.ClassType).ToList();

        var matches = configuredClasses
            .Where(c =>
                string.Equals(c.ClassType.FullName, TargetTypeName, StringComparison.Ordinal)
                || string.Equals(c.ClassType.Name, TargetTypeName, StringComparison.Ordinal))
            .ToList();

        if (matches.Count == 0)
            throw new UserFriendlyException(
                $"'{TargetTypeName}' numaratör tanımlı ([RefCodeConfig]) geçerli bir entity değil.");

        if (matches.Count > 1)
            throw new UserFriendlyException(
                $"'{TargetTypeName}' birden fazla modülde bulunuyor; FullName kullanılmalıdır.");

        var targetClass = matches[0];
        var canonicalName = RefCodeConfigResolver.GetCanonicalTargetTypeName(targetClass.ClassType, configuredTypes);
        if (!string.Equals(TargetTypeName, canonicalName, StringComparison.Ordinal))
            throw new UserFriendlyException($"TargetTypeName tam olarak '{canonicalName}' olmalıdır.");

        var config = RefCodeConfigResolver.GetConfig(targetClass.ClassType)!;
        RefCodeConfigResolver.ValidateTargetProperty(targetClass);

        if (!string.IsNullOrWhiteSpace(DynamicPrefixField))
        {
            var expected = config.DynamicPrefixField?.Trim();
            if (string.IsNullOrEmpty(expected)
                || !string.Equals(DynamicPrefixField, expected, StringComparison.Ordinal))
            {
                throw new UserFriendlyException(
                    $"'{canonicalName}' için geçersiz DynamicPrefixField: '{DynamicPrefixField}'.");
            }

            RefCodeConfigResolver.ValidateFieldPath(targetClass, DynamicPrefixField, nameof(DynamicPrefixField));
        }

        if (!string.IsNullOrWhiteSpace(DynamicSuffixField))
        {
            var expected = config.DynamicSuffixField?.Trim();
            if (string.IsNullOrEmpty(expected)
                || !string.Equals(DynamicSuffixField, expected, StringComparison.Ordinal))
            {
                throw new UserFriendlyException(
                    $"'{canonicalName}' için geçersiz DynamicSuffixField: '{DynamicSuffixField}'.");
            }

            RefCodeConfigResolver.ValidateFieldPath(targetClass, DynamicSuffixField, nameof(DynamicSuffixField));
        }
    }
}