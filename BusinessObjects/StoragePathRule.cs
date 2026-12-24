using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.BusinessObjects
{
    [DefaultClassOptions]
    public class StoragePathRule : BaseObject
    {
        public StoragePathRule(Session session) : base(session) { }

        private string _entityName;
        public string EntityName
        {
            get => _entityName;
            set => SetPropertyValue(nameof(EntityName), ref _entityName, value);
        }

        private string _ruleKey = "Default";
        public string RuleKey
        {
            get => _ruleKey;
            set => SetPropertyValue(nameof(RuleKey), ref _ruleKey, value);
        }

        private string _rootFolderId;
        public string RootFolderId
        {
            get => _rootFolderId;
            set => SetPropertyValue(nameof(RootFolderId), ref _rootFolderId, value);
        }

        private string _rootFolderName;
        public string RootFolderName
        {
            get => _rootFolderName;
            set => SetPropertyValue(nameof(RootFolderName), ref _rootFolderName, value);
        }

        private string _segmentsJson;
        [Size(SizeAttribute.Unlimited)]
        public string SegmentsJson
        {
            get => _segmentsJson;
            set => SetPropertyValue(nameof(SegmentsJson), ref _segmentsJson, value);
        }

        private bool _isActive = true;
        public bool IsActive
        {
            get => _isActive;
            set => SetPropertyValue(nameof(IsActive), ref _isActive, value);
        }
    }

    public class PathSegmentDto
    {
        public string Type { get; set; }   // "field" | "static" | "system"
        public string Value { get; set; }  // "CrewCode", "Documents", "Year"
    }
}