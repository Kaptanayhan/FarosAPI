using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.CERTIFICATES.Entities
{
    [DefaultClassOptions]
    [Persistent("CertificateType")]
    public class CertificateType : CoreEntity
    {
        public CertificateType(Session session) : base(session) { }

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

        private CertificateCategory _category = CertificateCategory.Statutory;
        public CertificateCategory Category
        {
            get => _category;
            set => SetPropertyValue(nameof(Category), ref _category, value);
        }

        private CertificatePatternType _patternType = CertificatePatternType.Hssc5Year;
        public CertificatePatternType PatternType
        {
            get => _patternType;
            set => SetPropertyValue(nameof(PatternType), ref _patternType, value);
        }

        private int _validityMonths = 60;
        public int ValidityMonths
        {
            get => _validityMonths;
            set => SetPropertyValue(nameof(ValidityMonths), ref _validityMonths, value);
        }

        // ===== PENCERE & HATIRLATMA VARSAYILANLARI =====
        private int _defaultWindowMonthsBefore = 3;
        public int DefaultWindowMonthsBefore
        {
            get => _defaultWindowMonthsBefore;
            set => SetPropertyValue(nameof(DefaultWindowMonthsBefore), ref _defaultWindowMonthsBefore, value);
        }

        private int _defaultWindowMonthsAfter = 3;
        public int DefaultWindowMonthsAfter
        {
            get => _defaultWindowMonthsAfter;
            set => SetPropertyValue(nameof(DefaultWindowMonthsAfter), ref _defaultWindowMonthsAfter, value);
        }

        private int _defaultExpiringSoonDays = 60;
        public int DefaultExpiringSoonDays
        {
            get => _defaultExpiringSoonDays;
            set => SetPropertyValue(nameof(DefaultExpiringSoonDays), ref _defaultExpiringSoonDays, value);
        }

        // ===== ZORUNLULUK & DAVRANIŞ =====
        private bool _isStatutory = true;
        public bool IsStatutory
        {
            get => _isStatutory;
            set => SetPropertyValue(nameof(IsStatutory), ref _isStatutory, value);
        }

        private bool _requiresSurvey = true;
        public bool RequiresSurvey
        {
            get => _requiresSurvey;
            set
            {
                if (SetPropertyValue(nameof(RequiresSurvey), ref _requiresSurvey, value) && value)
                    RequiresAudit = false;
            }
        }

        private bool _requiresAudit;
        public bool RequiresAudit
        {
            get => _requiresAudit;
            set
            {
                if (SetPropertyValue(nameof(RequiresAudit), ref _requiresAudit, value) && value)
                    RequiresSurvey = false;
            }
        }

        // ===== EXTENSION KURALLARI =====
        private bool _allowExtension = true;
        public bool AllowExtension
        {
            get => _allowExtension;
            set => SetPropertyValue(nameof(AllowExtension), ref _allowExtension, value);
        }

        private int _maxSingleExtensionDays = 90;
        public int MaxSingleExtensionDays
        {
            get => _maxSingleExtensionDays;
            set => SetPropertyValue(nameof(MaxSingleExtensionDays), ref _maxSingleExtensionDays, value);
        }

        private int _maxTotalExtensionDays = 180;
        public int MaxTotalExtensionDays
        {
            get => _maxTotalExtensionDays;
            set => SetPropertyValue(nameof(MaxTotalExtensionDays), ref _maxTotalExtensionDays, value);
        }

        private int _maxExtensionCount = 2;
        public int MaxExtensionCount
        {
            get => _maxExtensionCount;
            set => SetPropertyValue(nameof(MaxExtensionCount), ref _maxExtensionCount, value);
        }

        // ===== UYGUNLUK (APPLICABILITY) =====
        // Örn: "BULK,TANKER,CONTAINER,GENERAL_CARGO" (boşsa tüm gemi tiplerine uygun)
        private string _applicableShipTypeCodes;
        [Size(500)]
        public string ApplicableShipTypeCodes
        {
            get => _applicableShipTypeCodes;
            set => SetPropertyValue(nameof(ApplicableShipTypeCodes), ref _applicableShipTypeCodes, value);
        }

        private int? _minGrossTonnage;
        public int? MinGrossTonnage
        {
            get => _minGrossTonnage;
            set => SetPropertyValue(nameof(MinGrossTonnage), ref _minGrossTonnage, value);
        }

        private int? _maxGrossTonnage;
        public int? MaxGrossTonnage
        {
            get => _maxGrossTonnage;
            set => SetPropertyValue(nameof(MaxGrossTonnage), ref _maxGrossTonnage, value);
        }

        private int? _minBuildYear;
        public int? MinBuildYear
        {
            get => _minBuildYear;
            set => SetPropertyValue(nameof(MinBuildYear), ref _minBuildYear, value);
        }

        // ===== MEVZUAT & AÇIKLAMA =====
        private string _regulationReference;
        [Size(500)]
        public string RegulationReference
        {
            get => _regulationReference;
            set => SetPropertyValue(nameof(RegulationReference), ref _regulationReference, value);
        }

        private string _baseInfo;
        [Size(1000)]
        public string BaseInfo
        {
            get => _baseInfo;
            set => SetPropertyValue(nameof(BaseInfo), ref _baseInfo, value);
        }
    }
}