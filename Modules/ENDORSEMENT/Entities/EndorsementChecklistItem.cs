using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.ENDORSEMENT.Entities
{
    [DefaultClassOptions]
    [Persistent("EndorsementChecklistItem")]
    public class EndorsementChecklistItem : CoreEntity
    {
        public EndorsementChecklistItem(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private Guid _endorsementOid;
        [Indexed]
        public Guid EndorsementOid
        {
            get => _endorsementOid;
            set => SetPropertyValue(nameof(EndorsementOid), ref _endorsementOid, value);
        }

        private string _docTypeCode;
        [Size(60)]
        [Indexed]
        public string DocTypeCode
        {
            get => _docTypeCode;
            set => SetPropertyValue(nameof(DocTypeCode), ref _docTypeCode, value);
        }

        private string _displayName;
        [Size(200)]
        public string DisplayName
        {
            get => _displayName;
            set => SetPropertyValue(nameof(DisplayName), ref _displayName, value);
        }

        private bool _matched;
        public bool Matched
        {
            get => _matched;
            set => SetPropertyValue(nameof(Matched), ref _matched, value);
        }

        // "Valid", "Expired", "Missing", "Manual"
        private string _reason = "Missing";
        [Size(30)]
        public string Reason
        {
            get => _reason;
            set => SetPropertyValue(nameof(Reason), ref _reason, value);
        }

        private Guid? _matchedDocumentOid;
        public Guid? MatchedDocumentOid
        {
            get => _matchedDocumentOid;
            set => SetPropertyValue(nameof(MatchedDocumentOid), ref _matchedDocumentOid, value);
        }

        private string _documentNumber;
        [Size(100)]
        public string DocumentNumber
        {
            get => _documentNumber;
            set => SetPropertyValue(nameof(DocumentNumber), ref _documentNumber, value);
        }

        private DateTime? _expiryDate;
        public DateTime? ExpiryDate
        {
            get => _expiryDate;
            set => SetPropertyValue(nameof(ExpiryDate), ref _expiryDate, value);
        }

        private string _driveFileUrl;
        [Size(500)]
        public string DriveFileUrl
        {
            get => _driveFileUrl;
            set => SetPropertyValue(nameof(DriveFileUrl), ref _driveFileUrl, value);
        }

        private bool _isManual;
        public bool IsManual
        {
            get => _isManual;
            set => SetPropertyValue(nameof(IsManual), ref _isManual, value);
        }

        private int _sortOrder;
        public int SortOrder
        {
            get => _sortOrder;
            set => SetPropertyValue(nameof(SortOrder), ref _sortOrder, value);
        }
    }
}