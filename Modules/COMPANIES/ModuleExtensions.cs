using DevExpress.ExpressApp.WebApi.Services;
using FarosAPI.WebApi.Modules.COMPANIES.Entities;

namespace FarosAPI.WebApi.Modules.COMPANIES
{
    public static class CompaniesModuleExtensions
    {
        public static WebApiOptions AddCompaniesModule(this WebApiOptions options)
        {
            options.BusinessObject<Company>();
            options.BusinessObject<CompanyContact>();
            return options;
        }
    }
}