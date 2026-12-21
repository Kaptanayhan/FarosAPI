using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.HostAdmin.Host
{
    // DİKKAT: WithSharedBusinessObjects() ve Web API OData listesine KESİNLİKLE ekleme!
    [DefaultClassOptions]
    [NavigationItem("Host Secrets")]
    public class HostGoogleCredential : BaseObject
    {
        public HostGoogleCredential(Session session) : base(session) { }

        string _credentialName;
        [Size(100)]
        public string CredentialName
        {
            get => _credentialName;
            set => SetPropertyValue(nameof(CredentialName), ref _credentialName, value);
        }

        // Boşsa tüm tenant'ların kullandığı varsayılan tek Service Account;
        // doluysa sadece o tenant'a özel JSON override'ı
        CustomTenant _tenant;
        public CustomTenant Tenant
        {
            get => _tenant;
            set => SetPropertyValue(nameof(Tenant), ref _tenant, value);
        }

        bool _isDefault = true;
        public bool IsDefault
        {
            get => _isDefault;
            set => SetPropertyValue(nameof(IsDefault), ref _isDefault, value);
        }

        bool _isActive = true;
        public bool IsActive
        {
            get => _isActive;
            set => SetPropertyValue(nameof(IsActive), ref _isActive, value);
        }

        // Google Service Account JSON Dosyası (tek yerde toplanır)
        private FileData googleDriveKeyFile;
        [Aggregated]
        [ExpandObjectMembers(ExpandObjectMembers.Never)]
        [Persistent("GoogleDriveKeyFile")]
        public FileData GoogleDriveKeyFile
        {
            get => googleDriveKeyFile;
            set => SetPropertyValue(nameof(GoogleDriveKeyFile), ref googleDriveKeyFile, value);
        }

        string _notes;
        [Size(500)]
        public string Notes
        {
            get => _notes;
            set => SetPropertyValue(nameof(Notes), ref _notes, value);
        }
    }
}