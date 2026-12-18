using System;
using DevExpress.Persistent.Validation;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.Common.Entities
{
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

        // Numaranın yazılacağı property adı. Örn: "RefCode", "DocumentNo", "CertificateNo"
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
            CurrentNumber = 1;
            NumberPadding = 5;
            IncludeYear = true;
            ResetYearly = false;
            LastResetYear = DateTime.UtcNow.Year;
            WrapSuffixInParentheses = true;
            SecurityHashLength = SecurityHashLength.None;
        }
    }
}