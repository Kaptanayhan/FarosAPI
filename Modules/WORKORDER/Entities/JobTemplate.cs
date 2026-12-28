using System;
using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.WORKORDER.Entities
{
    [DefaultClassOptions]
    [Persistent("JobTemplate")]
    public class JobTemplate : CoreEntity
    {
        public JobTemplate(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        // Örn: "Panama Change of Management"
        private string _name;
        [Size(200)]
        public string Name
        {
            get => _name;
            set => SetPropertyValue(nameof(Name), ref _name, value);
        }

        // Örn: "CHANGE_OF_MANAGEMENT" (opsiyonel kısa kod)
        private string _code;
        [Size(80)]
        [Indexed]
        public string Code
        {
            get => _code;
            set => SetPropertyValue(nameof(Code), ref _code, value);
        }

        // Bayrak filtresi (PAN, LBR, GEN vb.)
        private string _flagCode = "GEN";
        [Size(10)]
        [Indexed]
        public string FlagCode
        {
            get => _flagCode;
            set => SetPropertyValue(nameof(FlagCode), ref _flagCode, value);
        }

        // Zorunlu CatalogItem bağlantısı
        private Guid _catalogItemOid;
        [Indexed]
        public Guid CatalogItemOid
        {
            get => _catalogItemOid;
            set => SetPropertyValue(nameof(CatalogItemOid), ref _catalogItemOid, value);
        }

        // Rehber / adım adım açıklama metni
        private string _description;
        [Size(SizeAttribute.Unlimited)]
        public string Description
        {
            get => _description;
            set => SetPropertyValue(nameof(Description), ref _description, value);
        }

        // İlgili başvuru formu kodları (virgülle ayrılmış: "APP_POA,PAN_REG")
        private string _applicationFormCodesCsv;
        [Size(500)]
        public string ApplicationFormCodesCsv
        {
            get => _applicationFormCodesCsv;
            set => SetPropertyValue(nameof(ApplicationFormCodesCsv), ref _applicationFormCodesCsv, value);
        }

        // Etkilenen alt şablon kodları (virgülle ayrılmış: "MSMC_CHANGE,DMLC_CHANGE")
        private string _affectedTemplateCodesCsv;
        [Size(500)]
        public string AffectedTemplateCodesCsv
        {
            get => _affectedTemplateCodesCsv;
            set => SetPropertyValue(nameof(AffectedTemplateCodesCsv), ref _affectedTemplateCodesCsv, value);
        }

        // Alt checklist / gereksinim maddeleri
        [Association("JobTemplate-Items"), DevExpress.Xpo.Aggregated]
        public XPCollection<JobTemplateItem> Items => GetCollection<JobTemplateItem>(nameof(Items));
    }

    [DefaultClassOptions]
    [Persistent("JobTemplateItem")]
    public class JobTemplateItem : CoreEntity
    {
        public JobTemplateItem(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        private JobTemplate _template;
        [Association("JobTemplate-Items")]
        [Indexed]
        public JobTemplate Template
        {
            get => _template;
            set => SetPropertyValue(nameof(Template), ref _template, value);
        }

        private string _title;
        [Size(250)]
        public string Title
        {
            get => _title;
            set => SetPropertyValue(nameof(Title), ref _title, value);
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
    }
}