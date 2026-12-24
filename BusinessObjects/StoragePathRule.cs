using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.BusinessObjects
{
    [DefaultClassOptions]
    public class StoragePathRule : BaseObject
    {
        public StoragePathRule(Session session) : base(session) { }

        public string EntityName { get; set; }
        public string RuleKey { get; set; } = "Default";
        public string RootFolderId { get; set; }
        public string RootFolderName { get; set; }

        [Size(SizeAttribute.Unlimited)]
        public string SegmentsJson { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class PathSegmentDto
    {
        public string Type { get; set; }   // "field" | "static" | "system"
        public string Value { get; set; }  // "CrewCode", "Documents", "Year"
    }
}