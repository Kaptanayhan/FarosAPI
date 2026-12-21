using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;
using FarosAPI.WebApi.HostAdmin.Shared;
using System.Reflection.Metadata;
using ModuleDefinition = FarosAPI.WebApi.HostAdmin.Shared.ModuleDefinition;

namespace FarosAPI.WebApi.HostAdmin.Host
{
    public class TenantModuleSubscription : BaseObject
    {
        public TenantModuleSubscription(Session session) : base(session) { }

        CustomTenant _tenant;
        [Association("CustomTenant-ModuleSubscriptions")]
        public CustomTenant Tenant
        {
            get => _tenant;
            set => SetPropertyValue(nameof(Tenant), ref _tenant, value);
        }

        ModuleDefinition _module;
        public ModuleDefinition Module
        {
            get => _module;
            set => SetPropertyValue(nameof(Module), ref _module, value);
        }

        bool _isActive = true;
        public bool IsActive
        {
            get => _isActive;
            set => SetPropertyValue(nameof(IsActive), ref _isActive, value);
        }
    }
}