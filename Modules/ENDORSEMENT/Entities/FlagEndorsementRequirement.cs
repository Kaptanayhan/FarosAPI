using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.ENDORSEMENT.Entities
{
    [DefaultClassOptions]
    [Persistent("EndorsementRequirement")]
    public class EndorsementRequirement : CoreEntity
    {
        public EndorsementRequirement(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        // ISO-3 Standart: PAN, LBR, MHL, CMR, TUR, GEN
        private string _flagCode = "GEN";
        [Size(10)]
        [Indexed]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        // Endorsement standart kısa kodu: COC_MASTER, COC_CHOFF, GMDSS_GOC, SSO, DSD vb.
        private string _code;
        [Size(60)]
        [Indexed]
        public string Code
        {
            get => _code;
            set => SetPropertyValue(nameof(Code), ref _code, value);
        }

        // Ekranda görünen ad: "Master CoC Endorsement"
        private string _name;
        [Size(150)]
        public string Name
        {
            get => _name;
            set => SetPropertyValue(nameof(Name), ref _name, value);
        }

        // STCW Kuralı: "Reg. II/2, II/3"
        private string _stcwRule;
        [Size(100)]
        public string StcwRule
        {
            get => _stcwRule;
            set => SetPropertyValue(nameof(StcwRule), ref _stcwRule, value);
        }

        // Aranabilir combobox'tan seçilen CrewDocument / sertifika kodları (virgüllü CSV)
        // Örn: "PASSPORT,CREW_PHOTO,SEAMAN_BOOK,MEDICAL,BST,COC_MASTER,VER_COC,FORM_F76"
        private string _requiredDocCodesCsv;
        [Size(1000)]
        public string RequiredDocCodesCsv
        {
            get => _requiredDocCodesCsv;
            set => SetPropertyValue(nameof(RequiredDocCodesCsv), ref _requiredDocCodesCsv, value);
        }

        // Doğrulama (Verification) gerekiyor mu?
        private bool _requiresVerification;
        public bool RequiresVerification
        {
            get => _requiresVerification;
            set => SetPropertyValue(nameof(RequiresVerification), ref _requiresVerification, value);
        }

        // "NONE", "LINK", "EMAIL", "BOTH"
        private string _verificationMethod = "NONE";
        [Size(20)]
        public string VerificationMethod
        {
            get => _verificationMethod;
            set => SetPropertyValue(nameof(VerificationMethod), ref _verificationMethod, value);
        }

        private string _verificationTarget;
        [Size(300)]
        public string VerificationTarget
        {
            get => _verificationTarget;
            set => SetPropertyValue(nameof(VerificationTarget), ref _verificationTarget, value);
        }

        // İlgili başvuru formu kodu (opsiyonel)
        private string _applicationFormCode;
        [Size(100)]
        public string ApplicationFormCode
        {
            get => _applicationFormCode;
            set => SetPropertyValue(nameof(ApplicationFormCode), ref _applicationFormCode, value);
        }

        private string _notes;
        [Size(500)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }
    }
}