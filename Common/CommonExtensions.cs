using DevExpress.ExpressApp.WebApi.Services;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Common
{
    public static class CommonExtensions
    {
        public static WebApiOptions AddCommonModule(this WebApiOptions options)
        {
            options.BusinessObject<DocumentSequence>();
            options.BusinessObject<LookupItem>();
            options.BusinessObject<LegalEntity>();
            options.BusinessObject<BankAccount>();
            return options;
        }
    }
}