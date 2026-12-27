using DevExpress.ExpressApp.WebApi.Services;
using FarosAPI.WebApi.Modules.INVOICING.Entities;

namespace FarosAPI.WebApi.Modules.INVOICING
{
    public static class InvoiceModuleExtensions
    {
        public static void AddInvoiceModule(this WebApiOptions options)
        {
            options.BusinessObject<InvoiceLine>();
        }
    }
}