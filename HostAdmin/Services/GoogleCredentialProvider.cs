using System;
using System.IO;
using System.Text;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.HostAdmin.Host;

namespace FarosAPI.WebApi.HostAdmin.Services
{
    public class GoogleCredentialProvider : IGoogleCredentialProvider
    {
        private readonly INonSecuredObjectSpaceFactory objectSpaceFactory;

        public GoogleCredentialProvider(INonSecuredObjectSpaceFactory objectSpaceFactory)
        {
            this.objectSpaceFactory = objectSpaceFactory;
        }

        public string GetServiceAccountJson(Guid? tenantId = null)
        {
            using var os = objectSpaceFactory.CreateNonSecuredObjectSpace<HostGoogleCredential>();

            // Önce tenant'a özel JSON var mı bak, yoksa varsayılanı al
            HostGoogleCredential cred = null;
            if (tenantId.HasValue)
            {
                cred = os.FirstOrDefault<HostGoogleCredential>(
                    c => c.IsActive && c.Tenant != null && c.Tenant.Oid == tenantId.Value);
            }

            cred ??= os.FirstOrDefault<HostGoogleCredential>(
                c => c.IsActive && c.Tenant == null && c.IsDefault);

            if (cred?.GoogleDriveKeyFile == null || cred.GoogleDriveKeyFile.Size == 0)
                throw new InvalidOperationException("Aktif Google Service Account JSON dosyası bulunamadı.");

            using var ms = new MemoryStream();
            cred.GoogleDriveKeyFile.SaveToStream(ms);
            return Encoding.UTF8.GetString(ms.ToArray()).TrimStart('\uFEFF');
        }
    }
}