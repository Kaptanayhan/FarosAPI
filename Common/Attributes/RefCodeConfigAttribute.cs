#nullable enable
using DevExpress.ExpressApp;
using DevExpress.Xpo.Metadata;
using FarosAPI.WebApi.Common.Entities;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace FarosAPI.WebApi.Common.Attributes;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class RefCodeConfigAttribute : Attribute
{
    public string? DefaultPrefixTemplate { get; init; }
    public string? DefaultSuffixTemplate { get; init; }
    public int DefaultNumberPadding { get; init; } = 5;
    public string? DynamicPrefixField { get; init; }
    public string? DynamicSuffixField { get; init; }
}

public static class RefCodeConfigResolver
{
    public const string TargetPropertyName = "RefCode";

    public static RefCodeConfigAttribute? GetConfig(Type type) =>
        type.GetCustomAttribute<RefCodeConfigAttribute>(inherit: false);

    public static bool IsConfiguredEntity(Type type) =>
        !type.IsAbstract
        && typeof(CoreEntity).IsAssignableFrom(type)
        && type != typeof(DocumentSequence)
        && GetConfig(type) != null;

    public static string GetCanonicalTargetTypeName(Type entityType, IEnumerable<Type> allConfiguredTypes)
    {
        var duplicateCount = allConfiguredTypes.Count(t =>
            string.Equals(t.Name, entityType.Name, StringComparison.Ordinal));

        return duplicateCount > 1
            ? (entityType.FullName ?? entityType.Name)
            : entityType.Name;
    }

    public static void ValidateAttributeMetadata(XPClassInfo rootClass, RefCodeConfigAttribute config)
    {
        ValidateTargetProperty(rootClass);

        if (!string.IsNullOrWhiteSpace(config.DynamicPrefixField))
            ValidateFieldPath(rootClass, config.DynamicPrefixField.Trim(), nameof(config.DynamicPrefixField));

        if (!string.IsNullOrWhiteSpace(config.DynamicSuffixField))
            ValidateFieldPath(rootClass, config.DynamicSuffixField.Trim(), nameof(config.DynamicSuffixField));
    }

    public static void ValidateTargetProperty(XPClassInfo rootClass)
    {
        var prop = rootClass.FindMember(TargetPropertyName);
        if (prop == null || !prop.IsPersistent || !prop.IsPublic || prop.IsReadOnly || prop.MemberType != typeof(string))
            throw new UserFriendlyException(
                $"'{rootClass.ClassType.Name}' üzerinde yazılabilir string '{TargetPropertyName}' alanı bulunamadı.");
    }

    public static void ValidateFieldPath(XPClassInfo rootClass, string path, string fieldLabel)
    {
        if (path.Contains("..") || path.StartsWith('.') || path.EndsWith('.'))
            throw new UserFriendlyException($"{fieldLabel} yolu geçersiz: '{path}'.");

        var parts = path.Split('.', StringSplitOptions.TrimEntries);
        var current = rootClass;

        for (var i = 0; i < parts.Length; i++)
        {
            var member = current.FindMember(parts[i]);
            if (member == null || !member.IsPublic)
                throw new UserFriendlyException(
                    $"{fieldLabel} içindeki '{path}' alanı '{rootClass.ClassType.Name}' üzerinde bulunamadı.");

            if (i < parts.Length - 1)
            {
                if (member.ReferenceType == null)
                    throw new UserFriendlyException(
                        $"'{parts[i]}' ilişkili bir nesne olmadığı için alt alan okunamaz ('{path}').");
                current = member.ReferenceType;
            }
            else
            {
                var isCollection = member.MemberType != typeof(string)
                    && typeof(IEnumerable).IsAssignableFrom(member.MemberType);

                if (isCollection || (!member.IsPersistent && !member.IsAliased))
                    throw new UserFriendlyException(
                        $"{fieldLabel} son alanı '{parts[i]}' okunabilir tekil bir kolon/alias olmalıdır ('{path}').");
            }
        }
    }
}