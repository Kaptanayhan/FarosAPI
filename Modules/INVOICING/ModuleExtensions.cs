using DevExpress.ExpressApp.WebApi.Services; // CertificateModuleExtensions'taki using ile aynı olmalı
using FarosAPI.WebApi.Modules.INVOICING.Entities;

namespace FarosAPI.WebApi.Modules.INVOICING
{
    public static class InvoiceModuleExtensions
    {
        public static void AddInvoiceModule(this WebApiOptions options) // <-- CertificateModuleExtensions ile aynı tip
        {
            options.BusinessObject<InvoiceLine>();
            options.BusinessObject<InvoiceLineItem>();
            options.BusinessObject<InvoiceLineRule>();
        }
    }
}