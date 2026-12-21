// Path: FarosAPI.WebApi/Services/Google/FarosDriveHelper.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.DC;
using FarosAPI.WebApi.Common.Attributes;

namespace FarosAPI.WebApi.Services.Google
{
    public sealed class DriveFolderResult
    {
        public string EntityKey { get; set; }
        public string CategoryName { get; set; }
        public string CategoryFolderId { get; set; }
        public string RecordFolderId { get; set; }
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

        // Entity nesnesiyle pratik kullanım (NameProperty veya açık recordFolderName ile)
        public static Task<DriveFolderResult> EnsureHierarchyAsync(
            GoogleDriveService driveService,
            object entity,
            string recordFolderName = null,
            string existingCategoryFolderId = null,
            string existingRecordFolderId = null,
            string userEmail = null,
            bool createDefaultSubFolders = false)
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
                createDefaultSubFolders);
        }

        // Çekirdek motor: IHasGoogleFolder veya eski DriveCategory bağımlılığı yoktur.
        public static async Task<DriveFolderResult> EnsureHierarchyAsync(
            GoogleDriveService driveService,
            Type entityType,
            string recordFolderName,
            string existingCategoryFolderId = null,
            string existingRecordFolderId = null,
            string userEmail = null,
            bool createDefaultSubFolders = false)
        {
            if (driveService == null) throw new ArgumentNullException(nameof(driveService));
            if (entityType == null) throw new ArgumentNullException(nameof(entityType));

            var attr = GetDriveAttribute(entityType);
            string categoryName = SanitizeFolderName(attr?.Category ?? "GENERAL");
            string entityKey = GetEntityKey(entityType);

            // 1. Ana kategori klasörü (dışarıdan ID geldiyse Drive aramasını atlar)
            string categoryFolderId = string.IsNullOrWhiteSpace(existingCategoryFolderId)
                ? await driveService.GetOrCreateFolderAsync(categoryName, null)
                : existingCategoryFolderId.Trim();

            // 2. Opsiyonel kullanıcı erişim kontrolü
            if (!string.IsNullOrWhiteSpace(userEmail))
            {
                var existingPermissionId = await driveService.GetPermissionIdByEmailAsync(categoryFolderId, userEmail);
                if (string.IsNullOrEmpty(existingPermissionId))
                {
                    await driveService.GrantAccessByIdAsync(categoryFolderId, userEmail);
                }
            }

            // 3. Kayıt klasörü (recordFolderName verildiyse oluşturur/bulur)
            string recordFolderId = existingRecordFolderId?.Trim();
            if (string.IsNullOrWhiteSpace(recordFolderId) && !string.IsNullOrWhiteSpace(recordFolderName))
            {
                string cleanRecordName = SanitizeFolderName(recordFolderName);
                recordFolderId = await driveService.GetOrCreateFolderAsync(cleanRecordName, categoryFolderId);
            }

            var result = new DriveFolderResult
            {
                EntityKey = entityKey,
                CategoryName = categoryName,
                CategoryFolderId = categoryFolderId,
                RecordFolderId = recordFolderId
            };

            // 4. İstenirse [DriveFolder] içinde tanımlı standart alt klasörleri aç
            if (createDefaultSubFolders && !string.IsNullOrWhiteSpace(recordFolderId) && attr?.DefaultSubFolders?.Length > 0)
            {
                foreach (var sub in attr.DefaultSubFolders.Where(s => !string.IsNullOrWhiteSpace(s)))
                {
                    string cleanSub = SanitizeFolderName(sub);
                    result.SubFolderIds[cleanSub] = await driveService.GetOrCreateFolderAsync(cleanSub, recordFolderId);
                }
            }

            return result;
        }

        // Tekil alt klasör getir/oluştur (PHOTOS, DOCUMENTS vb.)
        public static Task<string> GetSubFolderIdAsync(
            GoogleDriveService driveService,
            string parentFolderId,
            string subFolderName)
        {
            if (driveService == null) throw new ArgumentNullException(nameof(driveService));
            return driveService.GetOrCreateFolderAsync(SanitizeFolderName(subFolderName), parentFolderId);
        }

        private static string SanitizeFolderName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "GENERAL";

            var cleaned = raw.Replace("\r", " ")
                             .Replace("\n", " ")
                             .Replace("\t", " ")
                             .Replace("/", "-")
                             .Replace("\\", "-");

            return Regex.Replace(cleaned, @"\s+", " ").Trim();
        }
    }
}