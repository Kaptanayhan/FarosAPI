using DevExpress.ExpressApp.WebApi.Services; // veya IWebApiOptions'ın olduğu namespace
using FarosAPI.WebApi.Modules.CERTIFICATES.Entities;

namespace FarosAPI.WebApi.Modules.CERTIFICATES
{
    public static class CertificateModuleExtensions
    {
        public static void AddCertificateModule(this WebApiOptions options)
        {
            options.BusinessObject<CertificateType>();
            options.BusinessObject<ShipCertificate>();
            options.BusinessObject<CertificateSurveyWindow>();
            options.BusinessObject<CertificateExtension>();
        }
    }
}