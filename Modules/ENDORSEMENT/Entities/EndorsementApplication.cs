using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects.Attributes;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.ENDORSEMENT.Entities
{
    public enum EndorsementApplicationStatus
    {
        Draft = 0,
        ReadyToApply = 1,
        Applied = 2,
        InProgress = 3,
        Completed = 4,
        Cancelled = 5
    }

    [DefaultClassOptions]
    [Persistent("EndorsementApplication")]
    [FolderEnabled("EndorsementApplication")]
    [RefCodeConfig(
        DefaultPrefixTemplate = "EAPP",
        DefaultSuffixTemplate = "",
        DefaultNumberPadding = 5,
        DynamicPrefixField = "",
        DynamicSuffixField = ""
    )]
    public class EndorsementApplication : CoreEntity
    {
        public EndorsementApplication(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => true;

        [PathField("RefCode")]
        public string ApplicationRefCode => RefCode; // EAPP-00001

        // Ana Taşıyıcı Bilgileri (Tekrar edilmez)
        private Guid _crewOid;
        [Indexed]
        public Guid CrewOid
        {
            get => _crewOid;
            set => SetPropertyValue(nameof(CrewOid), ref _crewOid, value);
        }

        private Guid? _companyOid;
        [Indexed]
        public Guid? CompanyOid
        {
            get => _companyOid;
            set => SetPropertyValue(nameof(CompanyOid), ref _companyOid, value);
        }

        private Guid? _shipOid;
        [Indexed]
        public Guid? ShipOid
        {
            get => _shipOid;
            set => SetPropertyValue(nameof(ShipOid), ref _shipOid, value);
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

        // Başvuru Formu Bilgileri (Ortak PDF)
        private string _formCode;
        [Size(50)]
        public string FormCode
        {
            get => _formCode;
            set => SetPropertyValue(nameof(FormCode), ref _formCode, value);
        }

        private string _applicationNo;
        [Size(60)]
        [Indexed]
        public string ApplicationNo
        {
            get => _applicationNo;
            set => SetPropertyValue(nameof(ApplicationNo), ref _applicationNo, value);
        }

        private DateTime? _appliedDate;
        public DateTime? AppliedDate
        {
            get => _appliedDate;
            set => SetPropertyValue(nameof(AppliedDate), ref _appliedDate, value);
        }

        private Guid? _applicationDocumentOid;
        public Guid? ApplicationDocumentOid
        {
            get => _applicationDocumentOid;
            set => SetPropertyValue(nameof(ApplicationDocumentOid), ref _applicationDocumentOid, value);
        }

        private EndorsementApplicationStatus _status = EndorsementApplicationStatus.Draft;
        [Indexed]
        public EndorsementApplicationStatus Status
        {
            get => _status;
            set => SetPropertyValue(nameof(Status), ref _status, value);
        }

        private string _notes;
        [Size(1000)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }

        // Altındaki tüm endorsement'lar (CoC, GMDSS, Tanker, SSO vb.)
        [Association("EndorsementApplication-Endorsements"), DevExpress.Xpo.Aggregated]
        public XPCollection<Endorsement> Endorsements => GetCollection<Endorsement>(nameof(Endorsements));
    }
}