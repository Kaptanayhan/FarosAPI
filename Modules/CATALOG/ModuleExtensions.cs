using DevExpress.ExpressApp.WebApi.Services;
using FarosAPI.WebApi.Modules.CATALOG.Entities;

namespace FarosAPI.WebApi.Modules.CATALOG
{
    public static class ModuleExtensions
    {
        public static WebApiOptions AddCatalogModule(this WebApiOptions options)
        {
            options.BusinessObject<CatalogItem>();
            return options;
        }
    }
}