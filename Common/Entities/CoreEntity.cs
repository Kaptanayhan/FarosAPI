using System;
using DevExpress.ExpressApp;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Common.Engines;

namespace FarosAPI.WebApi.Common.Entities
{
    [NonPersistent]
    public abstract class CoreEntity : BaseObject
    {
        protected CoreEntity(Session session) : base(session) { }

        // Otomatik numaratör kullanacak entity'ler bunu true olarak override eder.
        // Varsayılan false olduğundan, numara gerektirmeyen tablolarda ek DB sorgusu atılmaz.
        protected virtual bool ShouldUseDynamicSequence() => false;
        // ==========================================
        // REFERANS KODU & DEĞİŞMEZ ÇEKİRDEK
        // ==========================================
        private string _refCode;
        [Size(100)]
        public string RefCode
        {
            get => _refCode;
            set => SetPropertyValue(nameof(RefCode), ref _refCode, value);
        }

        // Prefix/Suffix değişiminde Regex kullanmadan güvenli yeniden oluşturma için çekirdek (Örn: 2026-00001-A1B2)
        private string _sequenceCore;
        [Size(64)]
        public string SequenceCore
        {
            get => _sequenceCore;
            set => SetPropertyValue(nameof(SequenceCore), ref _sequenceCore, value);
        }

        // ==========================================
        // DURUM & YUMUŞAK SİLME (SOFT DELETE)
        // ==========================================
        private bool _isActive;
        public bool IsActive
        {
            get => _isActive;
            set => SetPropertyValue(nameof(IsActive), ref _isActive, value);
        }

        private bool _isDeleted;
        public new bool IsDeleted
        {
            get => _isDeleted;
            set => SetPropertyValue(nameof(IsDeleted), ref _isDeleted, value);
        }

        // ==========================================
        // AUDIT (KAYIT TAKİBİ)
        // ==========================================
        private DateTime _createdOn;
        public DateTime CreatedOn
        {
            get => _createdOn;
            set => SetPropertyValue(nameof(CreatedOn), ref _createdOn, value);
        }

        private ApplicationUser _createdBy;
        public ApplicationUser CreatedBy
        {
            get => _createdBy;
            set => SetPropertyValue(nameof(CreatedBy), ref _createdBy, value);
        }

        private DateTime? _modifiedOn;
        public DateTime? ModifiedOn
        {
            get => _modifiedOn;
            set => SetPropertyValue(nameof(ModifiedOn), ref _modifiedOn, value);
        }

        private ApplicationUser _modifiedBy;
        public ApplicationUser ModifiedBy
        {
            get => _modifiedBy;
            set => SetPropertyValue(nameof(ModifiedBy), ref _modifiedBy, value);
        }

        // ==========================================
        // LIFECYCLE (YAŞAM DÖNGÜSÜ)
        // ==========================================
        public override void AfterConstruction()
        {
            base.AfterConstruction();

            CreatedOn = DateTime.UtcNow;
            IsActive = true;
            IsDeleted = false;

            var currentUser = GetCurrentUser();
            if (currentUser != null)
            {
                CreatedBy = currentUser;
            }
        }

        protected override void OnSaving()
        {
            // Önce çağrılır ki BaseObject.Oid boşsa atansın (hash üretiminde kullanılır)
            base.OnSaving();

            if (Session is NestedUnitOfWork) return;

            var currentUser = GetCurrentUser();

            if (Session.IsNewObject(this))
            {
                if (CreatedOn == default)
                    CreatedOn = DateTime.UtcNow;

                if (CreatedBy == null && currentUser != null)
                    CreatedBy = currentUser;
            }
            else
            {
                ModifiedOn = DateTime.UtcNow;

                if (currentUser != null)
                    ModifiedBy = currentUser;
            }

            if (ShouldUseDynamicSequence())
            {
                DynamicSequenceEngine.GenerateRefCode(Session, this);
            }
        }

        private ApplicationUser GetCurrentUser()
        {
            if (SecuritySystem.CurrentUserId is Guid userId && userId != Guid.Empty)
            {
                return Session.GetObjectByKey<ApplicationUser>(userId);
            }
            return null;
        }
    }
}