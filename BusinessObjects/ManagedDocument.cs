using System;
using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.BusinessObjects
{
    [DefaultClassOptions]
    [Persistent("ManagedDocument")]
    public class ManagedDocument : BaseObject
    {
        public ManagedDocument(Session session) : base(session) { }

        // Owner bağlantısı (Ship, Crew, Company vb.)
        private string _ownerEntityName;
        [Size(100)]
        [Indexed("OwnerOid")]
        public string OwnerEntityName
        {
            get => _ownerEntityName;
            set => SetPropertyValue(nameof(OwnerEntityName), ref _ownerEntityName, value);
        }

        private Guid _ownerOid;
        public Guid OwnerOid
        {
            get => _ownerOid;
            set => SetPropertyValue(nameof(OwnerOid), ref _ownerOid, value);
        }

        // Doküman kimliği ve sınıflandırma
        private string _documentType;
        [Size(100)]
        public string DocumentType
        {
            get => _documentType;
            set => SetPropertyValue(nameof(DocumentType), ref _documentType, value);
        }

        private string _originalFileName;
        [Size(255)]
        public string OriginalFileName
        {
            get => _originalFileName;
            set => SetPropertyValue(nameof(OriginalFileName), ref _originalFileName, value);
        }

        private string _storedFileName;
        [Size(255)]
        public string StoredFileName
        {
            get => _storedFileName;
            set => SetPropertyValue(nameof(StoredFileName), ref _storedFileName, value);
        }

        private string _documentNumber;
        [Size(100)]
        [Indexed]
        public string DocumentNumber
        {
            get => _documentNumber;
            set => SetPropertyValue(nameof(DocumentNumber), ref _documentNumber, value);
        }

        private string _issuingAuthority;
        [Size(200)]
        public string IssuingAuthority
        {
            get => _issuingAuthority;
            set => SetPropertyValue(nameof(IssuingAuthority), ref _issuingAuthority, value);
        }

        private string _description;
        [Size(500)]
        public string Description
        {
            get => _description;
            set => SetPropertyValue(nameof(Description), ref _description, value);
        }

        // Google Drive bilgileri
        private string _driveFolderId;
        [Size(150)]
        public string DriveFolderId
        {
            get => _driveFolderId;
            set => SetPropertyValue(nameof(DriveFolderId), ref _driveFolderId, value);
        }

        private string _driveFileId;
        [Size(150)]
        public string DriveFileId
        {
            get => _driveFileId;
            set => SetPropertyValue(nameof(DriveFileId), ref _driveFileId, value);
        }

        private string _driveFileUrl;
        [Size(500)]
        public string DriveFileUrl
        {
            get => _driveFileUrl;
            set => SetPropertyValue(nameof(DriveFileUrl), ref _driveFileUrl, value);
        }

        private string _mimeType;
        [Size(100)]
        public string MimeType
        {
            get => _mimeType;
            set => SetPropertyValue(nameof(MimeType), ref _mimeType, value);
        }

        private long _fileSizeBytes;
        public long FileSizeBytes
        {
            get => _fileSizeBytes;
            set => SetPropertyValue(nameof(FileSizeBytes), ref _fileSizeBytes, value);
        }

        // Geçerlilik & OCR (sonraki adım için hazır)
        private DateTime? _issueDate;
        public DateTime? IssueDate
        {
            get => _issueDate;
            set => SetPropertyValue(nameof(IssueDate), ref _issueDate, value);
        }

        private DateTime? _expiryDate;
        public DateTime? ExpiryDate
        {
            get => _expiryDate;
            set => SetPropertyValue(nameof(ExpiryDate), ref _expiryDate, value);
        }

        private string _ocrStatus = "None"; // None | Pending | Completed | Failed
        [Size(30)]
        public string OcrStatus
        {
            get => _ocrStatus;
            set => SetPropertyValue(nameof(OcrStatus), ref _ocrStatus, value);
        }

        private string _ocrRawJson;
        [Size(SizeAttribute.Unlimited)]
        public string OcrRawJson
        {
            get => _ocrRawJson;
            set => SetPropertyValue(nameof(OcrRawJson), ref _ocrRawJson, value);
        }

        private DateTime _uploadedAtUtc;
        public DateTime UploadedAtUtc
        {
            get => _uploadedAtUtc;
            set => SetPropertyValue(nameof(UploadedAtUtc), ref _uploadedAtUtc, value);
        }
        private bool _isArchived;
        public bool IsArchived
        {
            get => _isArchived;
            set => SetPropertyValue(nameof(IsArchived), ref _isArchived, value);
        }

        private DateTime? _archivedAtUtc;
        public DateTime? ArchivedAtUtc
        {
            get => _archivedAtUtc;
            set => SetPropertyValue(nameof(ArchivedAtUtc), ref _archivedAtUtc, value);
        }
    }
}