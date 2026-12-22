using System;
using System.IO;
using System.Text;
using DevExpress.Data.Filtering;
using DevExpress.Persistent.BaseImpl;
using DevExpress.Xpo;
using DevExpress.Xpo.DB;
using DevExpress.Xpo.Metadata;
using FarosAPI.WebApi.HostAdmin.Host;
using Microsoft.Extensions.Configuration;

namespace FarosAPI.WebApi.HostAdmin.Services
{
    public class GoogleCredentialProvider : IGoogleCredentialProvider
    {
        private readonly IConfiguration configuration;

        public GoogleCredentialProvider(IConfiguration configuration)
        {
            this.configuration = configuration;
        }

        public string GetServiceAccountJson(Guid? tenantId = null)
        {
            var hostConnectionString = configuration.GetConnectionString("ConnectionString");
            if (string.IsNullOrWhiteSpace(hostConnectionString))
                throw new InvalidOperationException("Host veritabanı bağlantı dizesi ('ConnectionString') bulunamadı.");

            hostConnectionString = hostConnectionString.Trim();
            if (!hostConnectionString.Contains("XpoProvider=", StringComparison.OrdinalIgnoreCase))
            {
                hostConnectionString = $"XpoProvider=MSSqlServer;{hostConnectionString}";
            }

            // Host DB'den izole okuma: Tenant ObjectSpace / AdditionalObjectSpaces bağımlılığı olmaz.
            var dict = new ReflectionDictionary();
            dict.GetDataStoreSchema(
                typeof(HostGoogleCredential),
                typeof(CustomTenant),
                typeof(TenantModuleSubscription),
                typeof(FileData));

            IDataLayer dataLayer = null;
            IDisposable[] objectsToDispose = null;

            try
            {
                dataLayer = XpoDefault.GetDataLayer(
                    hostConnectionString,
                    dict,
                    AutoCreateOption.SchemaAlreadyExists,
                    out objectsToDispose);

                using var uow = new UnitOfWork(dataLayer);

                // Önce tenant'a özel aktif JSON var mı bak, yoksa varsayılan aktif kaydı al
                HostGoogleCredential cred = null;
                if (tenantId.HasValue)
                {
                    cred = uow.FindObject<HostGoogleCredential>(
                        CriteriaOperator.Parse("IsActive = true And Tenant.Oid = ?", tenantId.Value));
                }

                cred ??= uow.FindObject<HostGoogleCredential>(
                    CriteriaOperator.Parse("IsActive = true And Tenant Is Null And IsDefault = true"));

                if (cred?.GoogleDriveKeyFile == null || cred.GoogleDriveKeyFile.Size == 0)
                    throw new InvalidOperationException("Aktif Google Service Account JSON dosyası bulunamadı.");

                using var ms = new MemoryStream();
                cred.GoogleDriveKeyFile.SaveToStream(ms);

                if (ms.Length == 0)
                    throw new InvalidOperationException("Google Service Account JSON dosyası boş görünüyor.");

                return Encoding.UTF8.GetString(ms.ToArray()).TrimStart('\uFEFF');
            }
            finally
            {
                (dataLayer as IDisposable)?.Dispose();
                if (objectsToDispose != null)
                {
                    foreach (var item in objectsToDispose)
                    {
                        item?.Dispose();
                    }
                }
            }
        }
    }
}