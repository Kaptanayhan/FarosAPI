using DevExpress.ExpressApp.WebApi.Services;
using FarosAPI.WebApi.Modules.VENDOR.Entities;
using FarosAPI.WebApi.Modules.VENDORS.Entities;

namespace FarosAPI.WebApi.Modules.VENDOR
{
    public static class ModuleExtensions
    {
        public static WebApiOptions AddVendorModule(this WebApiOptions options)
        {
            options.BusinessObject<Vendor>();
            options.BusinessObject<VendorRateCard>();
            options.BusinessObject<VendorContact>();
            return options;
        }
    }
}