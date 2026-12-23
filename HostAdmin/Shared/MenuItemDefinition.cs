using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;

namespace FarosAPI.WebApi.HostAdmin.Shared
{
    [DefaultClassOptions]
    [NavigationItem("Host Settings")]
    public class MenuItemDefinition : BaseObject
    {
        public MenuItemDefinition(Session session) : base(session) { }

        ModuleDefinition _module;
        [Association("Module-MenuItems")]
        public ModuleDefinition Module
        {
            get => _module;
            set => SetPropertyValue(nameof(Module), ref _module, value);
        }

        string _key;
        [Indexed(Unique = true), Size(80)]
        public string Key
        {
            get => _key;
            set => SetPropertyValue(nameof(Key), ref _key, value);
        }

        string _parentKey;
        [Size(80)]
        public string ParentKey
        {
            get => _parentKey;
            set => SetPropertyValue(nameof(ParentKey), ref _parentKey, value);
        }

        string _title;
        [Size(120)]
        public string Title
        {
            get => _title;
            set => SetPropertyValue(nameof(Title), ref _title, value);
        }

        string _routeKey;
        [Size(120)]
        public string RouteKey
        {
            get => _routeKey;
            set => SetPropertyValue(nameof(RouteKey), ref _routeKey, value);
        }

        bool _isVisible = true;
        public bool IsVisible
        {
            get => _isVisible;
            set => SetPropertyValue(nameof(IsVisible), ref _isVisible, value);
        }

        int _sortOrder;
        public int SortOrder
        {
            get => _sortOrder;
            set => SetPropertyValue(nameof(SortOrder), ref _sortOrder, value);
        }

        private string menuArea = "main";
        [Size(32)]
        public string MenuArea
        {
            get => menuArea;
            set => SetPropertyValue(nameof(MenuArea), ref menuArea, value);
        }

        private string itemKind = "item";
        [Size(32)]
        public string ItemKind
        {
            get => itemKind;
            set => SetPropertyValue(nameof(ItemKind), ref itemKind, value);
        }

        private string iconKey;
        [Size(64)]
        public string IconKey
        {
            get => iconKey;
            set => SetPropertyValue(nameof(IconKey), ref iconKey, value);
        }

        private string requiredScope = "tenant_user";
        [Size(32)]
        public string RequiredScope
        {
            get => requiredScope;
            set => SetPropertyValue(nameof(RequiredScope), ref requiredScope, value);
        }

        private bool isPinned;
        public bool IsPinned
        {
            get => isPinned;
            set => SetPropertyValue(nameof(IsPinned), ref isPinned, value);
        }

        private bool isSystem;
        public bool IsSystem
        {
            get => isSystem;
            set => SetPropertyValue(nameof(IsSystem), ref isSystem, value);
        }
    }
}