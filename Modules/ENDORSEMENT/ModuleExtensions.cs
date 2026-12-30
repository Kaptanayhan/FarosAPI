using DevExpress.ExpressApp.WebApi.Services;
using FarosAPI.WebApi.Modules.ENDORSEMENT.Entities;

namespace FarosAPI.WebApi.Modules.ENDORSEMENT
{
    public static class EndorsementModuleExtensions
    {
        public static WebApiOptions AddEndorsementModule(this WebApiOptions options)
        {
            options.BusinessObject<Endorsement>();
            options.BusinessObject<EndorsementType>();
            options.BusinessObject<EndorsementRequirement>();
            options.BusinessObject<EndorsementChecklistItem>();
            return options;
        }
    }
}