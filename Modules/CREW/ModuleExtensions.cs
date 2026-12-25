using DevExpress.ExpressApp.WebApi.Services;
using FarosAPI.WebApi.Modules.CREW.Entities;

namespace FarosAPI.WebApi.Modules.CREW;

public static class CrewModuleExtensions
{
    public static WebApiOptions AddCrewModule(this WebApiOptions options)
    {
        options.BusinessObject<Crew>();
        return options;
    }
}