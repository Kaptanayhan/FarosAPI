using System;
using System.Security.Cryptography;
using System.Text;
using DevExpress.Data.Filtering;
using DevExpress.Xpo;
using DevExpress.Xpo.Metadata;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;

namespace FarosAPI.WebApi.Common.Engines
{
    public static class DynamicSequenceEngine
    {
        /// <summary>
        /// Yeni kayıtta atomik olarak yeni numara üretir.
        /// DocumentSequence tablosunda henüz kayıt yoksa sınıfın [RefCodeConfig] attribute'undan otomatik oluşturur.
        /// Mevcut kayıtta sadece DynamicPrefixField veya DynamicSuffixField değiştiyse,
        /// SequenceCore değerine dokunmadan kodu yeniden kurar.
        /// </summary>
        public static void GenerateRefCode(Session session, CoreEntity targetObject, bool forceGenerate = false)
        {
            if (session == null || targetObject == null || session is NestedUnitOfWork) return;
            if (targetObject is DocumentSequence) return;

            string targetTypeName = targetObject.GetType().Name;

            using var lookupUow = new UnitOfWork(session.DataLayer);

            var seq = lookupUow.FindObject<DocumentSequence>(
                CriteriaOperator.Parse("TargetTypeName = ? And IsActive = true And IsDeleted = false", targetTypeName));

            // Eğer DB'de henüz ayar yapılmamışsa, [RefCodeConfig] attribute'undan otomatik oluştur
            if (seq == null)
            {
                seq = EnsureSequenceFromAttribute(lookupUow, targetObject.GetType(), targetTypeName);
            }

            if (seq == null || string.IsNullOrWhiteSpace(seq.TargetProperty)) return;

            XPMemberInfo targetMember = targetObject.ClassInfo.FindMember(seq.TargetProperty);
            if (targetMember == null) return;

            bool isNew = session.IsNewObject(targetObject);
            string currentValue = targetMember.GetValue(targetObject)?.ToString();

            // 1. MEVCUT KAYIT: Sadece dinamik alan değiştiyse ve SequenceCore varsa prefix/suffix yenile
            if (!isNew && !forceGenerate)
            {
                bool dynamicChanged =
                    IsDynamicFieldModified(targetObject, seq.DynamicPrefixField) ||
                    IsDynamicFieldModified(targetObject, seq.DynamicSuffixField);

                if (!dynamicChanged) return;
                if (string.IsNullOrWhiteSpace(targetObject.SequenceCore)) return;

                string updatedPrefix = CalculatePrefix(seq, targetObject);
                string updatedSuffix = CalculateSuffix(seq, targetObject);
                string updatedCode = BuildFullCode(updatedPrefix, targetObject.SequenceCore, updatedSuffix);

                if (updatedCode != currentValue)
                {
                    targetMember.SetValue(targetObject, updatedCode);
                }

                return;
            }

            // Hedef kolon zaten doluysa yeni numara tüketme (manuel girilmiş veya önceden üretilmiş)
            if (!string.IsNullOrWhiteSpace(currentValue)) return;

            // 2. YENİ KAYIT: SQL Server üzerinde atomik sayaç artırma (multi-container güvenli)
            int currentYear = DateTime.UtcNow.Year;
            int claimedNumber = ClaimNextNumberAtomic(lookupUow, seq.Oid, currentYear);

            int padding = seq.NumberPadding > 0 ? seq.NumberPadding : 5;
            string formattedNumber = claimedNumber.ToString($"D{padding}");
            string yearStr = seq.IncludeYear ? currentYear.ToString() : "";

            string hashStr = "";
            if (seq.SecurityHashLength != SecurityHashLength.None)
            {
                Guid effectiveOid = targetObject.Oid != Guid.Empty ? targetObject.Oid : Guid.NewGuid();
                string rawInput = $"{effectiveOid}_{targetTypeName}_{yearStr}_{formattedNumber}";
                hashStr = GenerateDeterministicHash(rawInput, (int)seq.SecurityHashLength);
            }

            string core = BuildCore(yearStr, formattedNumber, hashStr, seq.YearAfterNumber);
            string prefix = CalculatePrefix(seq, targetObject);
            string suffix = CalculateSuffix(seq, targetObject);
            string generatedCode = BuildFullCode(prefix, core, suffix);

            targetObject.SequenceCore = core;
            targetMember.SetValue(targetObject, generatedCode);
        }

        private static DocumentSequence EnsureSequenceFromAttribute(UnitOfWork uow, Type entityType, string targetTypeName)
        {
            var config = RefCodeConfigResolver.GetConfig(entityType);
            if (config == null) return null;

            // Aynı anda iki istek gelirse ve arada başka biri oluşturduysa tekrar kontrol et
            var existing = uow.FindObject<DocumentSequence>(
                CriteriaOperator.Parse("TargetTypeName = ? And IsDeleted = false", targetTypeName));
            if (existing != null) return existing.IsActive ? existing : null;

            var seq = new DocumentSequence(uow)
            {
                SequenceName = $"{targetTypeName} Default Sequence",
                TargetTypeName = targetTypeName,
                TargetProperty = RefCodeConfigResolver.TargetPropertyName,
                PrefixTemplate = config.DefaultPrefixTemplate ?? "",
                SuffixTemplate = config.DefaultSuffixTemplate ?? "",
                NumberPadding = config.DefaultNumberPadding > 0 ? config.DefaultNumberPadding : 5,
                DynamicPrefixField = config.DynamicPrefixField ?? "",
                DynamicSuffixField = config.DynamicSuffixField ?? "",
                CurrentNumber = 1,
                IncludeYear = true,
                ResetYearly = false,
                LastResetYear = DateTime.UtcNow.Year,
                WrapSuffixInParentheses = true,
                SecurityHashLength = SecurityHashLength.None,
                IsActive = true
            };

            uow.CommitChanges();
            return seq;
        }

        private static int ClaimNextNumberAtomic(UnitOfWork uow, Guid sequenceOid, int currentYear)
        {
            const string sql = @"
UPDATE [DocumentSequence]
SET
    [CurrentNumber] = CASE
        WHEN [ResetYearly] = 1 AND [LastResetYear] IS NOT NULL AND [LastResetYear] < @year THEN 2
        ELSE [CurrentNumber] + 1
    END,
    [LastResetYear] = CASE
        WHEN [ResetYearly] = 1 AND [LastResetYear] IS NOT NULL AND [LastResetYear] < @year THEN @year
        WHEN [LastResetYear] IS NULL THEN @year
        ELSE [LastResetYear]
    END
OUTPUT
    CASE
        WHEN deleted.[ResetYearly] = 1 AND deleted.[LastResetYear] IS NOT NULL AND deleted.[LastResetYear] < @year THEN 1
        ELSE deleted.[CurrentNumber]
    END
WHERE [Oid] = @oid AND [GCRecord] IS NULL;";

            object result = uow.ExecuteScalar(
                sql,
                new[] { "@oid", "@year" },
                new object[] { sequenceOid, currentYear });

            if (result == null || result == DBNull.Value)
                throw new InvalidOperationException($"DocumentSequence kaydı bulunamadı veya güncellenemedi (Oid: {sequenceOid}).");

            return Convert.ToInt32(result);
        }

        private static string CalculatePrefix(DocumentSequence seq, CoreEntity targetObject)
        {
            string prefix = seq.PrefixTemplate?.Trim() ?? "";
            string dynVal = ResolvePropertyValue(targetObject, seq.DynamicPrefixField);

            if (!string.IsNullOrWhiteSpace(dynVal))
            {
                prefix = string.IsNullOrEmpty(prefix) ? dynVal : $"{prefix}-{dynVal}";
            }

            return prefix;
        }

        private static string CalculateSuffix(DocumentSequence seq, CoreEntity targetObject)
        {
            string suffix = seq.SuffixTemplate?.Trim() ?? "";
            string dynVal = ResolvePropertyValue(targetObject, seq.DynamicSuffixField);

            if (!string.IsNullOrWhiteSpace(dynVal))
            {
                suffix = string.IsNullOrEmpty(suffix) ? dynVal : $"{suffix}-{dynVal}";
            }

            if (!string.IsNullOrWhiteSpace(suffix) && seq.WrapSuffixInParentheses)
            {
                suffix = $"({suffix})";
            }

            return suffix;
        }

        private static string BuildCore(string yearStr, string formattedNumber, string hashStr, bool yearAfterNumber)
        {
            var sb = new StringBuilder();

            if (!string.IsNullOrEmpty(yearStr) && !yearAfterNumber)
                sb.Append(yearStr).Append('-');

            sb.Append(formattedNumber);

            if (!string.IsNullOrEmpty(yearStr) && yearAfterNumber)
                sb.Append('-').Append(yearStr);

            if (!string.IsNullOrEmpty(hashStr))
                sb.Append('-').Append(hashStr);

            return sb.ToString();
        }

        private static string BuildFullCode(string prefix, string core, string suffix)
        {
            var sb = new StringBuilder();

            if (!string.IsNullOrWhiteSpace(prefix))
                sb.Append(prefix.Trim()).Append('-');

            sb.Append(core);

            if (!string.IsNullOrWhiteSpace(suffix))
                sb.Append('-').Append(suffix.Trim());

            return sb.ToString();
        }

        private static bool IsDynamicFieldModified(CoreEntity targetObject, string fieldPath)
        {
            if (string.IsNullOrWhiteSpace(fieldPath)) return false;

            string rootFieldName = fieldPath.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[0];
            var member = targetObject.ClassInfo.FindMember(rootFieldName);
            return member != null && member.GetModified(targetObject);
        }

        // Düz alan ("Status") veya ilişkili alan ("City.Code") değerini güvenle okur
        private static string ResolvePropertyValue(object target, string propertyPath)
        {
            if (target == null || string.IsNullOrWhiteSpace(propertyPath))
                return null;

            object current = target;
            foreach (var segment in propertyPath.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (current is XPBaseObject xpObj)
                {
                    var member = xpObj.ClassInfo.FindMember(segment);
                    if (member == null) return null;
                    current = member.GetValue(xpObj);
                }
                else
                {
                    var prop = current.GetType().GetProperty(segment);
                    if (prop == null) return null;
                    current = prop.GetValue(current);
                }

                if (current == null) return null;
            }

            return current.ToString()?.Trim();
        }

        private static string GenerateDeterministicHash(string input, int length)
        {
            byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            string hex = Convert.ToHexString(hashBytes);
            return hex[..Math.Min(length, hex.Length)];
        }
    }
}