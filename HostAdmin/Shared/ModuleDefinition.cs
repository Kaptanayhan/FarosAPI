using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.HostAdmin.Shared
{
    [DefaultClassOptions]
    [NavigationItem("Host Settings")]
    public class ModuleDefinition : BaseObject
    {
        public ModuleDefinition(Session session) : base(session) { }

        string _code;
        [Indexed(Unique = true), Size(50)]
        public string Code
        {
            get => _code;
            set => SetPropertyValue(nameof(Code), ref _code, value);
        }

        string _name;
        [Size(150)]
        public string Name
        {
            get => _name;
            set => SetPropertyValue(nameof(Name), ref _name, value);
        }

        // True ise TenantModuleSubscription kaydı olmasa da tüm aktif tenant'lara açıktır (ör. CORE).
        bool _isCore;
        public bool IsCore
        {
            get => _isCore;
            set => SetPropertyValue(nameof(IsCore), ref _isCore, value);
        }

        bool _isActive = true;
        public bool IsActive
        {
            get => _isActive;
            set => SetPropertyValue(nameof(IsActive), ref _isActive, value);
        }

        int _sortOrder;
        public int SortOrder
        {
            get => _sortOrder;
            set => SetPropertyValue(nameof(SortOrder), ref _sortOrder, value);
        }

        [Association("Module-MenuItems"), Aggregated]
        public XPCollection<MenuItemDefinition> MenuItems
            => GetCollection<MenuItemDefinition>(nameof(MenuItems));
    }
}