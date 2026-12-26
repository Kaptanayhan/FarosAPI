using System;
using System.Linq;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.CERTIFICATES.Entities
{
    [DefaultClassOptions]
    [Persistent("CertificateExtension")]
    public class CertificateExtension : CoreEntity
    {
        public CertificateExtension(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private ShipCertificate _shipCertificate;
        [Association("ShipCertificate-Extensions")]
        [Indexed]
        public ShipCertificate ShipCertificate
        {
            get => _shipCertificate;
            set => SetPropertyValue(nameof(ShipCertificate), ref _shipCertificate, value);
        }

        private DateTime _extensionDate;
        public DateTime ExtensionDate
        {
            get => _extensionDate;
            set => SetPropertyValue(nameof(ExtensionDate), ref _extensionDate, value);
        }

        private int _extensionDays;
        public int ExtensionDays
        {
            get => _extensionDays;
            set => SetPropertyValue(nameof(ExtensionDays), ref _extensionDays, value);
        }

        private DateTime? _newExpiryDate;
        public DateTime? NewExpiryDate
        {
            get => _newExpiryDate;
            set => SetPropertyValue(nameof(NewExpiryDate), ref _newExpiryDate, value);
        }

        private ExtensionStatus _status = ExtensionStatus.Requested;
        public ExtensionStatus Status
        {
            get => _status;
            set => SetPropertyValue(nameof(Status), ref _status, value);
        }

        private string _approvalNumber;
        [Size(100)]
        public string ApprovalNumber
        {
            get => _approvalNumber;
            set => SetPropertyValue(nameof(ApprovalNumber), ref _approvalNumber, value);
        }

        private string _grantedBy;
        [Size(150)]
        public string GrantedBy
        {
            get => _grantedBy;
            set => SetPropertyValue(nameof(GrantedBy), ref _grantedBy, value);
        }

        private string _reason;
        [Size(500)]
        public string Reason
        {
            get => _reason;
            set => SetPropertyValue(nameof(Reason), ref _reason, value);
        }

        protected override void OnSaving()
        {
            base.OnSaving();

            if (ShipCertificate == null || Status != ExtensionStatus.Approved)
                return;

            var type = ShipCertificate.CertificateType;
            if (type != null)
            {
                if (!type.AllowExtension)
                    throw new InvalidOperationException("Bu sertifika tipi için uzatma izni yok.");

                var approved = ShipCertificate.Extensions
                    .Where(x => x.Status == ExtensionStatus.Approved && x.Oid != Oid)
                    .ToList();

                if (approved.Count >= type.MaxExtensionCount)
                    throw new InvalidOperationException("Maksimum uzatma sayısı aşıldı.");

                if (ExtensionDays > type.MaxSingleExtensionDays)
                    throw new InvalidOperationException($"Tek seferlik uzatma limiti ({type.MaxSingleExtensionDays} gün) aşıldı.");

                if (approved.Sum(x => x.ExtensionDays) + ExtensionDays > type.MaxTotalExtensionDays)
                    throw new InvalidOperationException($"Toplam uzatma limiti ({type.MaxTotalExtensionDays} gün) aşıldı.");
            }

            if (ShipCertificate.ExpiryDate.HasValue && ShipCertificate.ExpiryDate.Value.Date < DateTime.Today)
                throw new InvalidOperationException("Süresi dolmuş sertifikaya uzatma verilemez.");

            if (ShipCertificate.SurveyWindows.Any(w => w.IsMandatory && w.State == SurveyWindowState.Overdue))
                throw new InvalidOperationException("Zorunlu sörvey penceresi kaçırılmış sertifikaya uzatma verilemez.");
        }
    }
}