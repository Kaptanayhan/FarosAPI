using System;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Modules.ENDORSEMENT.Entities;

namespace FarosAPI.WebApi.Modules.ENDORSEMENT.Services
{
    public static class EndorsementLifecycleEngine
    {
        /// <summary>
        /// Ana taşıyıcıya (EndorsementApplication) ortak END_APPLICATION PDF yüklendiğinde
        /// bağlı tüm Endorsement kayıtlarını aynı anda Applied durumuna geçirir.
        /// </summary>
        public static void OnApplicationDocumentUploaded(IObjectSpace os, Guid applicationOid, ManagedDocument doc)
        {
            if (doc == null)
                return;

            var app = os.GetObjectByKey<EndorsementApplication>(applicationOid);
            if (app == null)
                return;

            app.ApplicationDocumentOid = doc.Oid;
            app.AppliedDate ??= doc.IssueDate ?? DateTime.UtcNow.Date;
            if (!string.IsNullOrWhiteSpace(doc.DocumentNumber) && string.IsNullOrWhiteSpace(app.ApplicationNo))
                app.ApplicationNo = doc.DocumentNumber;

            app.Status = EndorsementApplicationStatus.Applied;

            foreach (var endorsement in app.Endorsements)
            {
                if (endorsement.Status == EndorsementStatus.MissingDocuments ||
                    endorsement.Status == EndorsementStatus.DocumentsReady)
                {
                    endorsement.Status = EndorsementStatus.Applied;
                }
            }
        }

        /// <summary>
        /// Endorsement'a özel belge (END_CRA, END_FT) yüklendiğinde
        /// ilgili Endorsement tarihlerini ve Status/Stepper adımını otomatik ilerletir.
        /// (Eski tekil END_APPLICATION çağrıları gelirse Application üzerinden günceller.)
        /// </summary>
        public static void OnDocumentUploaded(IObjectSpace os, Guid endorsementOid, ManagedDocument doc)
        {
            if (doc == null || string.IsNullOrWhiteSpace(doc.DocumentType))
                return;

            var endorsement = os.GetObjectByKey<Endorsement>(endorsementOid);
            if (endorsement == null)
                return;

            var type = doc.DocumentType.Trim().ToUpperInvariant();

            switch (type)
            {
                case "END_APPLICATION":
                    if (endorsement.Application != null)
                    {
                        OnApplicationDocumentUploaded(os, endorsement.Application.Oid, doc);
                    }
                    else if (endorsement.Status == EndorsementStatus.MissingDocuments ||
                             endorsement.Status == EndorsementStatus.DocumentsReady)
                    {
                        endorsement.Status = EndorsementStatus.Applied;
                    }
                    break;

                case "END_CRA":
                    endorsement.CraIssuedDate ??= doc.IssueDate ?? DateTime.UtcNow.Date;
                    if (doc.ExpiryDate.HasValue)
                        endorsement.CraExpiryDate = doc.ExpiryDate;
                    if (!string.IsNullOrWhiteSpace(doc.DocumentNumber) && string.IsNullOrWhiteSpace(endorsement.CertificateNo))
                        endorsement.CertificateNo = doc.DocumentNumber;

                    if (endorsement.Status != EndorsementStatus.FullTermIssued)
                    {
                        endorsement.Status = EndorsementStatus.CraActive;
                    }
                    break;

                case "END_FT":
                    endorsement.FullTermIssuedDate ??= doc.IssueDate ?? DateTime.UtcNow.Date;
                    if (doc.ExpiryDate.HasValue)
                        endorsement.FullTermExpiryDate = doc.ExpiryDate;
                    if (!string.IsNullOrWhiteSpace(doc.DocumentNumber))
                        endorsement.CertificateNo = doc.DocumentNumber;

                    endorsement.Status = EndorsementStatus.FullTermIssued;
                    break;
            }
        }

        /// <summary>
        /// Checklist kontrolü (check-requirements) sonrası otomatik durum güncellemesi.
        /// İleri aşamadaki (Applied / CraActive / FullTermIssued) kayıtları geri çekmez.
        /// </summary>
        public static void OnRequirementsChecked(Endorsement endorsement, bool allMatched, int totalCount)
        {
            if (endorsement == null || totalCount == 0)
                return;

            if (endorsement.Status == EndorsementStatus.Applied ||
                endorsement.Status == EndorsementStatus.CraActive ||
                endorsement.Status == EndorsementStatus.FullTermIssued)
            {
                return;
            }

            endorsement.Status = allMatched
                ? EndorsementStatus.DocumentsReady
                : EndorsementStatus.MissingDocuments;
        }
    }
}