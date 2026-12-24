using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;
using System;

namespace FarosAPI.WebApi.BusinessObjects
{
    [DefaultClassOptions]
    [Persistent("EntityStorageFolder")]
    public class EntityStorageFolder : BaseObject
    {
        public EntityStorageFolder(Session session) : base(session) { }

        private string _entityName;
        [Size(100)]
        [Indexed("EntityOid;RuleKey", Unique = true)]
        public string EntityName
        {
            get => _entityName;
            set => SetPropertyValue(nameof(EntityName), ref _entityName, value);
        }

        private Guid _entityOid;
        public Guid EntityOid
        {
            get => _entityOid;
            set => SetPropertyValue(nameof(EntityOid), ref _entityOid, value);
        }

        private string _ruleKey = "Default";
        [Size(50)]
        public string RuleKey
        {
            get => _ruleKey;
            set => SetPropertyValue(nameof(RuleKey), ref _ruleKey, value);
        }

        private string _folderId;
        [Size(150)]
        public string FolderId
        {
            get => _folderId;
            set => SetPropertyValue(nameof(FolderId), ref _folderId, value);
        }

        private string _folderUrl;
        [Size(500)]
        public string FolderUrl
        {
            get => _folderUrl;
            set => SetPropertyValue(nameof(FolderUrl), ref _folderUrl, value);
        }

        private DateTime _lastSyncedAtUtc;
        public DateTime LastSyncedAtUtc
        {
            get => _lastSyncedAtUtc;
            set => SetPropertyValue(nameof(LastSyncedAtUtc), ref _lastSyncedAtUtc, value);
        }
    }
}