using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.WORKORDER.Entities
{
    public enum MatrixRuleType
    {
        Requirement = 0,   // Checklist / Task / Evrak
        Application = 1,   // Form / Başvuru şablonu
        AffectedJob = 2    // Zincirleme etkilenen alt iş / sertifika
    }

    public enum MatrixTriggerMode
    {
        Immediate = 0,          // Ana iş açılınca hemen aktif
        OnParentApproved = 1    // Ana iş onaylanınca ("Süreci Başlat") aktifleşir
    }

    public enum MatrixRecurrenceType
    {
        None = 0,
        Monthly = 1,
        Quarterly = 2,
        Annual = 3,
        Biennial = 4,
        FiveYear = 5
    }

    [DefaultClassOptions]
    [Persistent("RuleEffectMatrix")]
    public class RuleEffectMatrix : CoreEntity
    {
        public RuleEffectMatrix(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private string _sourceOperationCode;
        [Size(80)]
        [Indexed]
        public string SourceOperationCode
        {
            get => _sourceOperationCode;
            set => SetPropertyValue(nameof(SourceOperationCode), ref _sourceOperationCode, value);
        }

        private Guid _catalogItemOid;
        [Indexed]
        public Guid CatalogItemOid
        {
            get => _catalogItemOid;
            set => SetPropertyValue(nameof(CatalogItemOid), ref _catalogItemOid, value);
        }

        // Bayrak filtresi (Ship.FlagCode ile eşleşir; "GEN" tüm bayraklara uygulanır)
        private string _flagCode = "GEN";
        [Size(10)]
        [Indexed]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        private MatrixRuleType _ruleType = MatrixRuleType.Requirement;
        [Indexed]
        public MatrixRuleType RuleType
        {
            get => _ruleType;
            set => SetPropertyValue(nameof(RuleType), ref _ruleType, value);
        }

        private int _sortOrder;
        public int SortOrder
        {
            get => _sortOrder;
            set => SetPropertyValue(nameof(SortOrder), ref _sortOrder, value);
        }

        private string _targetCode;
        [Size(80)]
        [Indexed]
        public string TargetCode
        {
            get => _targetCode;
            set => SetPropertyValue(nameof(TargetCode), ref _targetCode, value);
        }

        private string _targetTitle;
        [Size(250)]
        public string TargetTitle
        {
            get => _targetTitle;
            set => SetPropertyValue(nameof(TargetTitle), ref _targetTitle, value);
        }

        private string _description;
        [Size(SizeAttribute.Unlimited)]
        public string Description
        {
            get => _description;
            set => SetPropertyValue(nameof(Description), ref _description, value);
        }

        private string _targetEntityName;
        [Size(80)]
        public string TargetEntityName
        {
            get => _targetEntityName;
            set => SetPropertyValue(nameof(TargetEntityName), ref _targetEntityName, value);
        }

        private string _nextOperationCode;
        [Size(80)]
        public string NextOperationCode
        {
            get => _nextOperationCode;
            set => SetPropertyValue(nameof(NextOperationCode), ref _nextOperationCode, value);
        }

        private MatrixTriggerMode _triggerMode = MatrixTriggerMode.OnParentApproved;
        public MatrixTriggerMode TriggerMode
        {
            get => _triggerMode;
            set => SetPropertyValue(nameof(TriggerMode), ref _triggerMode, value);
        }

        private MatrixRecurrenceType _recurrenceType = MatrixRecurrenceType.None;
        public MatrixRecurrenceType RecurrenceType
        {
            get => _recurrenceType;
            set => SetPropertyValue(nameof(RecurrenceType), ref _recurrenceType, value);
        }

        private int _recurrenceReminderDays = 30;
        public int RecurrenceReminderDays
        {
            get => _recurrenceReminderDays;
            set => SetPropertyValue(nameof(RecurrenceReminderDays), ref _recurrenceReminderDays, value);
        }

        private bool _isMandatory = true;
        public bool IsMandatory
        {
            get => _isMandatory;
            set => SetPropertyValue(nameof(IsMandatory), ref _isMandatory, value);
        }

        private string _dedupKey;
        [Size(120)]
        public string DedupKey
        {
            get => _dedupKey;
            set => SetPropertyValue(nameof(DedupKey), ref _dedupKey, value);
        }
    }
}