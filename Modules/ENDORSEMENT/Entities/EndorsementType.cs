using DevExpress.Persistent.Base;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Modules.ENDORSEMENT.Entities
{
    [DefaultClassOptions]
    [Persistent("EndorsementType")]
    public class EndorsementType : CoreEntity
    {
        public EndorsementType(Session session) : base(session) { }

        protected override bool ShouldUseDynamicSequence() => false;

        // Tüm bayraklarda ortak tekil kod: COC_MASTER, GMDSS_GOC, SSO, DSD vb.
        private string _code;
        [Size(60)]
        [Indexed("GCRecord", Unique = true)]
        public string Code
        {
            get => _code;
            set => SetPropertyValue(nameof(Code), ref _code, value);
        }

        private string _name;
        [Size(200)]
        public string Name
        {
            get => _name;
            set => SetPropertyValue(nameof(Name), ref _name, value);
        }

        private string _stcwRule;
        [Size(100)]
        public string StcwRule
        {
            get => _stcwRule;
            set => SetPropertyValue(nameof(StcwRule), ref _stcwRule, value);
        }

        private string _baseDocument;
        [Size(200)]
        public string BaseDocument
        {
            get => _baseDocument;
            set => SetPropertyValue(nameof(BaseDocument), ref _baseDocument, value);
        }
    }
}