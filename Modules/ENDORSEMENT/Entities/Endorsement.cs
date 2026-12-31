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
        CraActive = 3,
        FullTermIssued = 4,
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

        [PathField("RefCode")]
        public string EndorsementRefCode => RefCode; // END-00001

        // Ana Taşıyıcı (Crew, Company, Ship, FlagCode, ApplicationNo, AppliedDate burada durur)
        private EndorsementApplication _application;
        [Association("EndorsementApplication-Endorsements")]
        [Indexed]
        public EndorsementApplication Application
        {
            get => _application;
            set => SetPropertyValue(nameof(Application), ref _application, value);
        }

        // Tip & Makam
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

        // Örn: "FAST;VERIFICATION;DUPLICATE;EXTENSION"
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

        // Belge No & Tarihler (Sadece bu Endorsement'a ait CRA / Full-Term)
        private string _certificateNo;
        [Size(60)]
        [Indexed]
        public string CertificateNo
        {
            get => _certificateNo;
            set => SetPropertyValue(nameof(CertificateNo), ref _certificateNo, value);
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

        private DateTime? _fullTermExpiryDate;
        [Indexed]
        public DateTime? FullTermExpiryDate
        {
            get => _fullTermExpiryDate;
            set => SetPropertyValue(nameof(FullTermExpiryDate), ref _fullTermExpiryDate, value);
        }

        // Durum & Kilit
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

        [PathField("Belge Tipi (FT/CRA)")]
        public string TypeLabel => Status switch
        {
            EndorsementStatus.FullTermIssued => "Full Term",
            EndorsementStatus.CraActive => "CRA / Provisional",
            EndorsementStatus.Applied => "Application",
            _ => "Draft"
        };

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
            if (Application != null && (Application.AppliedDate.HasValue || !string.IsNullOrWhiteSpace(Application.ApplicationNo)))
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
            if (!string.IsNullOrWhiteSpace(Application?.FlagCode))
                parts.Add(Application.FlagCode.Trim().ToUpperInvariant());

            parts.Add(EndorsementTypeCode.Trim().ToUpperInvariant());

            if (!string.IsNullOrWhiteSpace(ExtrasCsv))
            {
                var extras = ExtrasCsv.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                parts.Add($"({string.Join("+", extras).ToUpperInvariant()})");
            }

            ShortCode = string.Join(" - ", parts);
        }
    }
}