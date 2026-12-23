using System;
using System.Collections.Generic;
using System.Linq;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.DC;
using DevExpress.ExpressApp.Updating;
using DevExpress.ExpressApp.Xpo;
using DevExpress.Xpo;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi;

public sealed class FarosAPIModule : ModuleBase
{
    public FarosAPIModule()
    {
        RequiredModuleTypes.Add(typeof(DevExpress.ExpressApp.SystemModule.SystemModule));
        RequiredModuleTypes.Add(typeof(DevExpress.ExpressApp.Security.SecurityModule));

        // CoreEntity türevlerini ve Modules.* / Common.Entities altındaki tüm XPO entity'lerini tek seferde otomatik kaydet.
        // HostAdmin sınıfları WithSharedBusinessObjects / WithCustomTenantType üzerinden yönetildiği için dışarıda bırakılır.
        var entityTypes = typeof(FarosAPIModule).Assembly
            .GetExportedTypes()
            .Where(t =>
                t.IsClass &&
                !t.IsAbstract &&
                !t.IsGenericTypeDefinition &&
                typeof(IXPObject).IsAssignableFrom(t) &&
                !t.IsDefined(typeof(NonPersistentAttribute), false) &&
                !(t.Namespace?.StartsWith("FarosAPI.WebApi.HostAdmin", StringComparison.Ordinal) ?? false) &&
                (
                    typeof(CoreEntity).IsAssignableFrom(t) ||
                    (t.Namespace?.StartsWith("FarosAPI.WebApi.Modules.", StringComparison.Ordinal) ?? false) ||
                    t.Namespace == "FarosAPI.WebApi.Common.Entities"
                ));

        foreach (var entityType in entityTypes)
        {
            AdditionalExportedTypes.Add(entityType);
        }
    }

    public override IEnumerable<ModuleUpdater> GetModuleUpdaters(IObjectSpace objectSpace, Version versionFromDB)
    {
        ModuleUpdater updater = new DatabaseUpdate.Updater(objectSpace, versionFromDB);
        return new ModuleUpdater[] { updater };
    }

    public override void Setup(XafApplication application)
    {
        base.Setup(application);
    }

    public override void CustomizeTypesInfo(ITypesInfo typesInfo)
    {
        base.CustomizeTypesInfo(typesInfo);
        CalculatedPersistentAliasHelper.CustomizeTypesInfo(typesInfo);
    }
}