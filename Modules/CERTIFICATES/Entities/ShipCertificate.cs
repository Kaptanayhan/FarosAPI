using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects.Attributes;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.Modules.CERTIFICATES.Services;
using System;

namespace FarosAPI.WebApi.Modules.CERTIFICATES.Entities
{
    [DefaultClassOptions]
    [Persistent("ShipCertificate")]
    [RefCodeConfig(
        DefaultPrefixTemplate = "CERT",
        DefaultSuffixTemplate = "",
        DefaultNumberPadding = 5,
        DynamicPrefixField = "",
        DynamicSuffixField = ""
    )]
    [FolderEnabled("Ship Certificate / Gemi Sertifikası")]
    public class ShipCertificate : CoreEntity
    {
        public ShipCertificate(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => true;

        // ===== STORAGE RULES PATH FIELDS =====
        [NonPersistent]
        [PathField("Sertifika Kodu")]
        public string CertRefCode => RefCode;

        [NonPersistent]
        [PathField("Sertifika Tip Kodu")]
        public string CertificateTypeCode => CertificateType?.Code;

        // ===== KİMLİK & İLİŞKİ =====
        private Guid _shipOid;
        [Indexed]
        public Guid ShipOid
        {
            get => _shipOid;
            set => SetPropertyValue(nameof(ShipOid), ref _shipOid, value);
        }

        private CertificateType _certificateType;
        [Indexed]
        public CertificateType CertificateType
        {
            get => _certificateType;
            set => SetPropertyValue(nameof(CertificateType), ref _certificateType, value);
        }

        private string _certificateNo;
        [Size(100)]
        [Indexed]
        [PathField("Sertifika Seri No")]
        public string CertificateNo
        {
            get => _certificateNo;
            set => SetPropertyValue(nameof(CertificateNo), ref _certificateNo, value);
        }

        private string _flagCode;
        [Size(10)]
        [Indexed]
        [PathField("Bayrak Kodu")]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        private string _issuingAuthority;
        [Size(200)]
        public string IssuingAuthority
        {
            get => _issuingAuthority;
            set => SetPropertyValue(nameof(IssuingAuthority), ref _issuingAuthority, value);
        }

        private CertificateIssueType _issueType = CertificateIssueType.FullTerm;
        public CertificateIssueType IssueType
        {
            get => _issueType;
            set => SetPropertyValue(nameof(IssueType), ref _issueType, value);
        }

        // ===== TARİH & DÖNGÜ =====
        private DateTime? _anniversaryDate;
        public DateTime? AnniversaryDate
        {
            get => _anniversaryDate;
            set => SetPropertyValue(nameof(AnniversaryDate), ref _anniversaryDate, value);
        }

        private DateTime? _cycleReferenceDate;
        public DateTime? CycleReferenceDate
        {
            get => _cycleReferenceDate;
            set => SetPropertyValue(nameof(CycleReferenceDate), ref _cycleReferenceDate, value);
        }

        private DateTime? _issueDate;
        public DateTime? IssueDate
        {
            get => _issueDate;
            set => SetPropertyValue(nameof(IssueDate), ref _issueDate, value);
        }

        private DateTime? _expiryDate;
        [Indexed]
        public DateTime? ExpiryDate
        {
            get => _expiryDate;
            set => SetPropertyValue(nameof(ExpiryDate), ref _expiryDate, value);
        }

        private bool _isPermanent;
        public bool IsPermanent
        {
            get => _isPermanent;
            set => SetPropertyValue(nameof(IsPermanent), ref _isPermanent, value);
        }

        private CertificateLifecycleStatus _status = CertificateLifecycleStatus.Draft;
        [Indexed]
        public CertificateLifecycleStatus Status
        {
            get => _status;
            set => SetPropertyValue(nameof(Status), ref _status, value);
        }

        // ===== POLİMORFİK DOKÜMAN & WORKORDER BAĞI =====
        private Guid? _activeDocumentOid;
        public Guid? ActiveDocumentOid
        {
            get => _activeDocumentOid;
            set => SetPropertyValue(nameof(ActiveDocumentOid), ref _activeDocumentOid, value);
        }

        private Guid? _lastWorkOrderOid;
        public Guid? LastWorkOrderOid
        {
            get => _lastWorkOrderOid;
            set => SetPropertyValue(nameof(LastWorkOrderOid), ref _lastWorkOrderOid, value);
        }

        private string _notes;
        [Size(SizeAttribute.Unlimited)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }

        // ===== KOLEKSİYONLAR =====
        [Association("ShipCertificate-SurveyWindows"), DevExpress.Xpo.Aggregated]
        public XPCollection<CertificateSurveyWindow> SurveyWindows =>
            GetCollection<CertificateSurveyWindow>(nameof(SurveyWindows));

        [Association("ShipCertificate-Extensions"), DevExpress.Xpo.Aggregated]
        public XPCollection<CertificateExtension> Extensions =>
            GetCollection<CertificateExtension>(nameof(Extensions));

        public void RecalculateLifecycle(int expiringSoonDays = 30)
        {
            CertificateLifecycleEngine.Recalculate(this, expiringSoonDays);
        }
    }
}