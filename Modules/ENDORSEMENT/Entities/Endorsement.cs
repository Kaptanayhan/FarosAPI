using System;
using System.Collections.Generic;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects.Attributes;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.ENDORSEMENT.Entities
{
    public enum EndorsementStatus
    {
        MissingDocuments = 0,
        DocumentsReady = 1,
        Applied = 2,
        CraActive = 3,          // Eski: ProvisionalIssued
        FullTermIssued = 4,     // Eski: FTIssued
        Deficiency = 5,
        Locked = 6,
        Expired = 7,
        Cancelled = 8
    }

    [DefaultClassOptions]
    [Persistent("Endorsement")]
    [FolderEnabled("Endorsement")]
    [RefCodeConfig(
        DefaultPrefixTemplate = "END",
        DefaultSuffixTemplate = "",
        DefaultNumberPadding = 5,
        DynamicPrefixField = "",
        DynamicSuffixField = ""
    )]
    public class Endorsement : CoreEntity
    {
        public Endorsement(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => true;
        [NonPersistent]
        [PathField("RefCode")]
        public string EndorsementRefCode => RefCode; // END-00001

        // =====================================================
        // SNAPSHOT İLİŞKİLER (Personel firma değiştirse de tarihçe bozulmaz)
        // =====================================================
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

        private Guid? _jobRequestOid;
        [Indexed]
        public Guid? JobRequestOid
        {
            get => _jobRequestOid;
            set => SetPropertyValue(nameof(JobRequestOid), ref _jobRequestOid, value);
        }

        // =====================================================
        // TİP, BAYRAK & MAKAM
        // =====================================================
        private string _flagCode;
        [Size(10)]
        [Indexed]
        [PathField("Bayrak Kodu")]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        private string _endorsementTypeCode;
        [Size(60)]
        [Indexed]
        [PathField("Endorsement Tipi")]
        public string EndorsementTypeCode
        {
            get => _endorsementTypeCode;
            set => SetPropertyValue(nameof(EndorsementTypeCode), ref _endorsementTypeCode, value);
        }

        private string _endorsementTypeName;
        [Size(150)]
        public string EndorsementTypeName
        {
            get => _endorsementTypeName;
            set => SetPropertyValue(nameof(EndorsementTypeName), ref _endorsementTypeName, value);
        }

        private string _issuingAuthority;
        [Size(200)]
        public string IssuingAuthority
        {
            get => _issuingAuthority;
            set => SetPropertyValue(nameof(IssuingAuthority), ref _issuingAuthority, value);
        }

        // Örn: "FA;DUPLICATE;VER;EXT"
        private string _extrasCsv;
        [Size(300)]
        public string ExtrasCsv
        {
            get => _extrasCsv;
            set => SetPropertyValue(nameof(ExtrasCsv), ref _extrasCsv, value);
        }

        private string _shortCode;
        [Size(150)]
        [PathField("ShortCode")]
        public string ShortCode
        {
            get => _shortCode;
            set => SetPropertyValue(nameof(ShortCode), ref _shortCode, value);
        }

        // =====================================================
        // NUMARALAR & STEPPER TARİHLERİ
        // =====================================================
        private string _applicationNo;
        [Size(60)]
        public string ApplicationNo
        {
            get => _applicationNo;
            set => SetPropertyValue(nameof(ApplicationNo), ref _applicationNo, value);
        }

        private string _certificateNo;
        [Size(60)]
        [Indexed]
        public string CertificateNo
        {
            get => _certificateNo;
            set => SetPropertyValue(nameof(CertificateNo), ref _certificateNo, value);
        }

        private DateTime? _appliedDate;
        public DateTime? AppliedDate
        {
            get => _appliedDate;
            set => SetPropertyValue(nameof(AppliedDate), ref _appliedDate, value);
        }

        private DateTime? _craIssuedDate;
        public DateTime? CraIssuedDate
        {
            get => _craIssuedDate;
            set => SetPropertyValue(nameof(CraIssuedDate), ref _craIssuedDate, value);
        }

        private DateTime? _craExpiryDate;
        public DateTime? CraExpiryDate
        {
            get => _craExpiryDate;
            set => SetPropertyValue(nameof(CraExpiryDate), ref _craExpiryDate, value);
        }

        private DateTime? _fullTermIssuedDate;
        public DateTime? FullTermIssuedDate
        {
            get => _fullTermIssuedDate;
            set => SetPropertyValue(nameof(FullTermIssuedDate), ref _fullTermIssuedDate, value);
        }

        private DateTime? _issueDate;
        public DateTime? IssueDate
        {
            get => _issueDate;
            set => SetPropertyValue(nameof(IssueDate), ref _issueDate, value);
        }

        private DateTime? _fullTermExpiryDate;
        [Indexed]
        public DateTime? FullTermExpiryDate
        {
            get => _fullTermExpiryDate;
            set => SetPropertyValue(nameof(FullTermExpiryDate), ref _fullTermExpiryDate, value);
        }

        // =====================================================
        // DURUM, KİLİT & STEPPER
        // =====================================================
        private EndorsementStatus _status = EndorsementStatus.MissingDocuments;
        [Indexed]
        public EndorsementStatus Status
        {
            get => _status;
            set => SetPropertyValue(nameof(Status), ref _status, value);
        }

        private bool _isLocked;
        public bool IsLocked
        {
            get => _isLocked;
            set => SetPropertyValue(nameof(IsLocked), ref _isLocked, value);
        }

        private string _notes;
        [Size(SizeAttribute.Unlimited)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }

        // Stepper Progress Bar (1..5)
        [NonPersistent]
        public int CurrentStep => Status switch
        {
            EndorsementStatus.MissingDocuments => 1,
            EndorsementStatus.DocumentsReady => 2,
            EndorsementStatus.Applied => 3,
            EndorsementStatus.CraActive => 4,
            EndorsementStatus.FullTermIssued => 5,
            EndorsementStatus.Locked => 5,
            _ => 1
        };

        [NonPersistent]
        [PathField("Belge Tipi (FT/CRA)")]
        public string TypeLabel => Status switch
        {
            EndorsementStatus.FullTermIssued => "Full Term",
            EndorsementStatus.CraActive => "CRA / Provisional",
            EndorsementStatus.Applied => "Application",
            _ => "Draft"
        };

        // Durum güncelleme kuralı (Engine)
        public void RecalculateStatus(bool allRequirementsCompleted, int openDeficiencyCount)
        {
            if (IsLocked)
            {
                Status = EndorsementStatus.Locked;
                return;
            }

            if (openDeficiencyCount > 0)
            {
                Status = EndorsementStatus.Deficiency;
                return;
            }

            if (FullTermIssuedDate.HasValue || FullTermExpiryDate.HasValue)
            {
                Status = EndorsementStatus.FullTermIssued;
                return;
            }

            if (CraIssuedDate.HasValue || CraExpiryDate.HasValue)
            {
                Status = EndorsementStatus.CraActive;
                return;
            }

            if (AppliedDate.HasValue || !string.IsNullOrWhiteSpace(ApplicationNo))
            {
                Status = EndorsementStatus.Applied;
                return;
            }

            Status = allRequirementsCompleted
                ? EndorsementStatus.DocumentsReady
                : EndorsementStatus.MissingDocuments;
        }

        protected override void OnSaving()
        {
            base.OnSaving();
            UpdateShortCode();
        }

        private void UpdateShortCode()
        {
            if (string.IsNullOrWhiteSpace(EndorsementTypeCode))
                return;

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(FlagCode))
                parts.Add(FlagCode.Trim().ToUpperInvariant());

            parts.Add(EndorsementTypeCode.Trim().ToUpperInvariant());

            if (!string.IsNullOrWhiteSpace(ExtrasCsv))
            {
                var extras = ExtrasCsv.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                foreach (var e in extras)
                    parts.Add(e.ToUpperInvariant());
            }

            ShortCode = string.Join(" - ", parts);
        }
    }
}