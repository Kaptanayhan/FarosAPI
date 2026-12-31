using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.INVOICING.Entities
{
    [DefaultClassOptions]
    [Persistent("InvoiceLineRule")]
    public class InvoiceLineRule : CoreEntity
    {
        public InvoiceLineRule(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        // Örn: "Endorsement", "ShipCertificate", "JobRequest"
        private string _entityName;
        [Size(100)]
        [Indexed("GCRecord", Unique = true)]
        public string EntityName
        {
            get => _entityName;
            set => SetPropertyValue(nameof(EntityName), ref _entityName, value);
        }

        // Örn: "{FlagCode} - {CrewFullName} ({Capacity}) Endorsement"
        private string _descriptionTemplate;
        [Size(500)]
        public string DescriptionTemplate
        {
            get => _descriptionTemplate;
            set => SetPropertyValue(nameof(DescriptionTemplate), ref _descriptionTemplate, value);
        }

        private string _defaultCurrency = "USD";
        [Size(10)]
        public string DefaultCurrency
        {
            get => _defaultCurrency;
            set => SetPropertyValue(nameof(DefaultCurrency), ref _defaultCurrency, value);
        }

        private bool _isInvoiceLineEnabled = true;
        public bool IsInvoiceLineEnabled
        {
            get => _isInvoiceLineEnabled;
            set => SetPropertyValue(nameof(IsInvoiceLineEnabled), ref _isInvoiceLineEnabled, value);
        }
    }
}