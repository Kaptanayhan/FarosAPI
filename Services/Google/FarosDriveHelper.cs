// Path: FarosAPI.WebApi/Services/Google/FarosDriveHelper.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.Common.Attributes;

namespace FarosAPI.WebApi.Services.Google
{
    public sealed class DriveFolderResult
    {
        public string EntityKey { get; set; }
        public string CategoryName { get; set; }
        public string CategoryFolderId { get; set; }
        public bool CategoryCreatedNew { get; set; }
        public string RecordFolderId { get; set; }
        public bool RecordCreatedNew { get; set; }
        public Dictionary<string, string> SubFolderIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public static class FarosDriveHelper
    {
        // Sınıf üzerindeki [DriveFolder] bilgisini okur (yoksa null döner)
        public static DriveFolderAttribute GetDriveAttribute(Type entityType)
        {
            if (entityType == null) return null;

            var typeInfo = XafTypesInfo.Instance?.FindTypeInfo(entityType);
            var attr = typeInfo?.FindAttribute<DriveFolderAttribute>();
            if (attr != null) return attr;

            return entityType.GetCustomAttributes(typeof(DriveFolderAttribute), false)
                             .FirstOrDefault() as DriveFolderAttribute;
        }

        public static string GetEntityKey(Type entityType)
        {
            if (entityType == null) return "GENERAL";
            var attr = GetDriveAttribute(entityType);
            return string.IsNullOrWhiteSpace(attr?.EntityKey)
                ? entityType.Name.ToUpperInvariant()
                : attr.EntityKey.Trim().ToUpperInvariant();
        }

        // "SERVICE REQUESTS" -> "SERVICE_REQUESTS" (drive-root-presets.json ile birebir uyumlu)
        public static string ToPresetKey(string name)
        {
            var clean = SanitizeFolderName(name).ToUpperInvariant();
            var key = Regex.Replace(clean, @"[\s\-]+", "_").Trim('_');
            return string.IsNullOrWhiteSpace(key) ? "GENERAL" : key;
        }

        // Entity nesnesiyle pratik kullanım (NameProperty veya açık recordFolderName ile)
        public static Task<DriveFolderResult> EnsureHierarchyAsync(
            GoogleDriveService driveService,
            object entity,
            string recordFolderName = null,
            string existingCategoryFolderId = null,
            string existingRecordFolderId = null,
            string userEmail = null,
            bool createDefaultSubFolders = false,
            string accessRole = "reader",
            IDictionary<string, string> recordAppProperties = null,
            CancellationToken ct = default)
        {
            if (entity == null) throw new ArgumentNullException(nameof(entity));

            var entityType = entity.GetType();
            var attr = GetDriveAttribute(entityType);

            if (string.IsNullOrWhiteSpace(recordFolderName) && !string.IsNullOrWhiteSpace(attr?.NameProperty))
            {
                var typeInfo = XafTypesInfo.Instance?.FindTypeInfo(entityType);
                recordFolderName = typeInfo?.FindMember(attr.NameProperty)?.GetValue(entity)?.ToString();
            }

            return EnsureHierarchyAsync(
                driveService,
                entityType,
                recordFolderName,
                existingCategoryFolderId,
                existingRecordFolderId,
                userEmail,
                createDefaultSubFolders,
                accessRole,
                recordAppProperties,
                ct);
        }

        // Çekirdek motor: IHasGoogleFolder veya eski DriveCategory bağımlılığı yoktur.
        public static async Task<DriveFolderResult> EnsureHierarchyAsync(
            GoogleDriveService driveService,
            Type entityType,
            string recordFolderName,
            string existingCategoryFolderId = null,
            string existingRecordFolderId = null,
            string userEmail = null,
            bool createDefaultSubFolders = false,
            string accessRole = "reader",
            IDictionary<string, string> recordAppProperties = null,
            CancellationToken ct = default)
        {
            if (driveService == null) throw new ArgumentNullException(nameof(driveService));
            if (entityType == null) throw new ArgumentNullException(nameof(entityType));

            var attr = GetDriveAttribute(entityType);
            string categoryName = SanitizeFolderName(attr?.Category ?? "GENERAL");
            string presetKey = ToPresetKey(categoryName);
            string entityKey = GetEntityKey(entityType);

            // 1. Ana kategori klasörü (ID geldiyse aramayı atlar; gelmediyse presetKey + isimle bulur/damgalar)
            string categoryFolderId;
            bool categoryCreatedNew = false;

            if (string.IsNullOrWhiteSpace(existingCategoryFolderId))
            {
                var catItem = await driveService.EnsurePresetFolderAsync(
                    categoryName,
                    parentFolderId: null,
                    presetKey: presetKey,
                    ct: ct);
                categoryFolderId = catItem.Id;
                categoryCreatedNew = catItem.CreatedNew;
            }
            else
            {
                categoryFolderId = existingCategoryFolderId.Trim();
            }

            // 2. Opsiyonel kullanıcı erişim kontrolü (varsayılan en az yetki: "reader")
            if (!string.IsNullOrWhiteSpace(userEmail))
            {
                string cleanEmail = userEmail.Trim();
                var existingPermissionId = await driveService.GetPermissionIdByEmailAsync(categoryFolderId, cleanEmail, ct);
                if (string.IsNullOrEmpty(existingPermissionId))
                {
                    await driveService.GrantAccessByIdAsync(categoryFolderId, cleanEmail, accessRole, ct);
                }
            }

            // 3. Kayıt klasörü (recordFolderName verildiyse oluşturur/bulur ve farosEntityKey damgalar)
            string recordFolderId = existingRecordFolderId?.Trim();
            bool recordCreatedNew = false;

            if (string.IsNullOrWhiteSpace(recordFolderId) && !string.IsNullOrWhiteSpace(recordFolderName))
            {
                string cleanRecordName = SanitizeFolderName(recordFolderName);
                var props = new Dictionary<string, string>
                {
                    ["farosEntityKey"] = entityKey
                };

                if (recordAppProperties != null)
                {
                    foreach (var kv in recordAppProperties)
                    {
                        if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value != null)
                            props[kv.Key] = kv.Value;
                    }
                }

                var recItem = await driveService.EnsurePresetFolderAsync(
                    cleanRecordName,
                    categoryFolderId,
                    presetKey: null,
                    appProperties: props,
                    ct: ct);

                recordFolderId = recItem.Id;
                recordCreatedNew = recItem.CreatedNew;
            }

            var result = new DriveFolderResult
            {
                EntityKey = entityKey,
                CategoryName = categoryName,
                CategoryFolderId = categoryFolderId,
                CategoryCreatedNew = categoryCreatedNew,
                RecordFolderId = recordFolderId,
                RecordCreatedNew = recordCreatedNew
            };

            // 4. İstenirse [DriveFolder] içinde tanımlı standart alt klasörleri aç
            if (createDefaultSubFolders && !string.IsNullOrWhiteSpace(recordFolderId) && attr?.DefaultSubFolders?.Length > 0)
            {
                foreach (var sub in attr.DefaultSubFolders.Where(s => !string.IsNullOrWhiteSpace(s)))
                {
                    string cleanSub = SanitizeFolderName(sub);
                    var subItem = await driveService.EnsurePresetFolderAsync(
                        cleanSub,
                        recordFolderId,
                        presetKey: null,
                        appProperties: new Dictionary<string, string>
                        {
                            ["farosSubFolderKey"] = ToPresetKey(cleanSub)
                        },
                        ct: ct);
                    result.SubFolderIds[cleanSub] = subItem.Id;
                }
            }

            return result;
        }

        // Tekil alt klasör getir/oluştur (PHOTOS, DOCUMENTS vb.)
        public static async Task<string> GetSubFolderIdAsync(
            GoogleDriveService driveService,
            string parentFolderId,
            string subFolderName,
            CancellationToken ct = default)
        {
            if (driveService == null) throw new ArgumentNullException(nameof(driveService));
            string cleanSub = SanitizeFolderName(subFolderName);
            var item = await driveService.EnsurePresetFolderAsync(
                cleanSub,
                parentFolderId,
                presetKey: null,
                appProperties: new Dictionary<string, string>
                {
                    ["farosSubFolderKey"] = ToPresetKey(cleanSub)
                },
                ct: ct);
            return item.Id;
        }

        private static string SanitizeFolderName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "GENERAL";

            var cleaned = Regex.Replace(raw, @"[\r\n\t\x00-\x1F]+", " ");
            cleaned = Regex.Replace(cleaned, @"[\\/:*?""<>|]+", "-");
            cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim().TrimEnd('.');

            if (string.IsNullOrWhiteSpace(cleaned) || cleaned == "." || cleaned == "..")
                return "GENERAL";

            if (cleaned.Length > 120)
                cleaned = cleaned.Substring(0, 120).Trim().TrimEnd('.');

            return string.IsNullOrWhiteSpace(cleaned) ? "GENERAL" : cleaned;
        }
    }
}