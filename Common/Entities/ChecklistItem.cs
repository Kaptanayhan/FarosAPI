using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.Common.Entities
{
    public enum ChecklistPriority
    {
        Low = 0,
        Normal = 1,
        High = 2,
        Urgent = 3
    }

    [DefaultClassOptions]
    [Persistent("ChecklistItem")]
    public class ChecklistItem : CoreEntity
    {
        public ChecklistItem(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        // Polimorfik Bağ: "JobRequest", "Endorsement", "ShipCertificate" veya kişisel To-Do için boş
        private string _ownerEntityName;
        [Size(80)]
        [Indexed]
        public string OwnerEntityName
        {
            get => _ownerEntityName;
            set => SetPropertyValue(nameof(OwnerEntityName), ref _ownerEntityName, value);
        }

        private Guid? _ownerOid;
        [Indexed]
        public Guid? OwnerOid
        {
            get => _ownerOid;
            set => SetPropertyValue(nameof(OwnerOid), ref _ownerOid, value);
        }

        // Hangi maddeden geldi (isteğe bağlı: "Requirement", "Application", "AffectedJob", "Todo")
        private string _itemType = "Requirement";
        [Size(40)]
        public string ItemType
        {
            get => _itemType;
            set => SetPropertyValue(nameof(ItemType), ref _itemType, value);
        }

        private string _title;
        [Size(250)]
        public string Title
        {
            get => _title;
            set => SetPropertyValue(nameof(Title), ref _title, value);
        }

        private string _notes;
        [Size(500)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }

        private bool _isCompleted;
        [Indexed]
        public bool IsCompleted
        {
            get => _isCompleted;
            set
            {
                if (SetPropertyValue(nameof(IsCompleted), ref _isCompleted, value))
                    CompletedOn = value ? DateTime.UtcNow : null;
            }
        }

        private DateTime? _completedOn;
        public DateTime? CompletedOn
        {
            get => _completedOn;
            set => SetPropertyValue(nameof(CompletedOn), ref _completedOn, value);
        }

        private bool _isMandatory = true;
        public bool IsMandatory
        {
            get => _isMandatory;
            set => SetPropertyValue(nameof(IsMandatory), ref _isMandatory, value);
        }

        private int _sortOrder;
        public int SortOrder
        {
            get => _sortOrder;
            set => SetPropertyValue(nameof(SortOrder), ref _sortOrder, value);
        }

        // Faz 9: Atanan Kişi, Son Tarih ve Kişisel To-Do desteği
        private Guid? _assignedToUserOid;
        [Indexed]
        public Guid? AssignedToUserOid
        {
            get => _assignedToUserOid;
            set => SetPropertyValue(nameof(AssignedToUserOid), ref _assignedToUserOid, value);
        }

        private DateTime? _dueDate;
        public DateTime? DueDate
        {
            get => _dueDate;
            set => SetPropertyValue(nameof(DueDate), ref _dueDate, value);
        }

        private ChecklistPriority _priority = ChecklistPriority.Normal;
        public ChecklistPriority Priority
        {
            get => _priority;
            set => SetPropertyValue(nameof(Priority), ref _priority, value);
        }

        private bool _isPrivate;
        public bool IsPrivate
        {
            get => _isPrivate;
            set => SetPropertyValue(nameof(IsPrivate), ref _isPrivate, value);
        }
    }
}