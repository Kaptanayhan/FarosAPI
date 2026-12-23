using System;
using System.Text.RegularExpressions;
using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl.MultiTenancy;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.HostAdmin.Host
{
    public class CustomTenant : Tenant
    {
        public CustomTenant(Session session) : base(session) { }

        bool _isActive = true;
        public bool IsActive
        {
            get => _isActive;
            set => SetPropertyValue(nameof(IsActive), ref _isActive, value);
        }

        bool _isDemo;
        public bool IsDemo
        {
            get => _isDemo;
            set => SetPropertyValue(nameof(IsDemo), ref _isDemo, value);
        }
        int _lookupPresetVersion;
        public int LookupPresetVersion
        {
            get => _lookupPresetVersion;
            set => SetPropertyValue(nameof(LookupPresetVersion), ref _lookupPresetVersion, value);
        }

        string _lookupPresetBusinessType;
        [Size(80)]
        public string LookupPresetBusinessType
        {
            get => _lookupPresetBusinessType;
            set => SetPropertyValue(nameof(LookupPresetBusinessType), ref _lookupPresetBusinessType, value);
        }
        // Firma aboneliği için tek bitiş tarihi (modüllerde ayrı expiry yok)
        DateTime? _subscriptionEndsOnUtc;
        public DateTime? SubscriptionEndsOnUtc
        {
            get => _subscriptionEndsOnUtc;
            set => SetPropertyValue(nameof(SubscriptionEndsOnUtc), ref _subscriptionEndsOnUtc, value);
        }

        // Config/drive-root-presets.json içindeki businessTypes[].code değeri (dropdown + kök klasör şablonu);
        // yetki veya menü mantığına bağlanmaz.
        string _businessTypeTag;
        [Size(80)]
        public string BusinessTypeTag
        {
            get => _businessTypeTag;
            set
            {
                if (!IsLoading && !IsSaving)
                    value = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

                SetPropertyValue(nameof(BusinessTypeTag), ref _businessTypeTag, value);
            }
        }

        string _defaultLanguage = "tr";
        [Size(10)]
        public string DefaultLanguage
        {
            get => _defaultLanguage;
            set => SetPropertyValue(nameof(DefaultLanguage), ref _defaultLanguage, value);
        }

        string _timeZoneId = "Europe/Istanbul";
        [Size(64)]
        public string TimeZoneId
        {
            get => _timeZoneId;
            set => SetPropertyValue(nameof(TimeZoneId), ref _timeZoneId, value);
        }

        // Drive ana klasör / Ortak Drive linki — yapıştırıldığında ID ayrıştırılır
        string _driveRootFolderUrl;
        [Size(500), ImmediatePostData]
        public string DriveRootFolderUrl
        {
            get => _driveRootFolderUrl;
            set
            {
                if (SetPropertyValue(nameof(DriveRootFolderUrl), ref _driveRootFolderUrl, value)
                    && !IsLoading && !IsSaving)
                {
                    DriveRootFolderId = ExtractDriveFolderId(value);
                }
            }
        }

        string _driveRootFolderId;
        [Size(150)]
        public string DriveRootFolderId
        {
            get => _driveRootFolderId;
            set => SetPropertyValue(nameof(DriveRootFolderId), ref _driveRootFolderId, value);
        }

        bool _driveAutoSync;
        public bool DriveAutoSync
        {
            get => _driveAutoSync;
            set => SetPropertyValue(nameof(DriveAutoSync), ref _driveAutoSync, value);
        }

        // Modül abonelikleri (ModuleDefinition üzerinde ters [Association] bilerek yok)
        [Association("CustomTenant-ModuleSubscriptions"), Aggregated]
        public XPCollection<TenantModuleSubscription> ModuleSubscriptions
            => GetCollection<TenantModuleSubscription>(nameof(ModuleSubscriptions));

        public static string ExtractDriveFolderId(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            var trimmed = input.Trim();

            var match = Regex.Match(trimmed, @"/folders/([a-zA-Z0-9_-]+)");
            if (match.Success) return match.Groups[1].Value;

            if (!trimmed.Contains('/') && !trimmed.Contains(' ') && !trimmed.Contains('?'))
                return trimmed;

            return null;
        }
    }
}