#nullable enable
using DevExpress.Data.Filtering;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Xpo;
using DevExpress.Xpo.DB.Exceptions;
using FarosAPI.WebApi.Common;
using FarosAPI.WebApi.Common.Attributes;
using FarosAPI.WebApi.Common.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;

namespace FarosAPI.WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/sequence-settings")]
public class DocumentSequenceSettingsController : ControllerBase
{
    private readonly IObjectSpaceFactory _objectSpaceFactory;

    public DocumentSequenceSettingsController(IObjectSpaceFactory objectSpaceFactory)
    {
        _objectSpaceFactory = objectSpaceFactory;
    }

    [HttpGet("{entityKey}")]
    public IActionResult Get(string entityKey)
    {
        using var objectSpace = _objectSpaceFactory.CreateObjectSpace<DocumentSequence>();

        var (targetType, canonicalName, config, error) = ResolveConfiguredEntity(objectSpace, entityKey);
        if (error != null)
            return error;

        if (objectSpace is XPObjectSpace xpOs)
        {
            var classInfo = xpOs.Session.Dictionary.GetClassInfo(targetType!);
            RefCodeConfigResolver.ValidateAttributeMetadata(classInfo, config!);
        }

        var seq = objectSpace.FindObject<DocumentSequence>(
            CriteriaOperator.Parse("TargetTypeName = ?", canonicalName));

        var prefixField = NormalizeOptional(config!.DynamicPrefixField);
        var suffixField = NormalizeOptional(config.DynamicSuffixField);

        return Ok(new DocumentSequenceSettingsDto
        {
            EntityKey = canonicalName!,
            TargetProperty = RefCodeConfigResolver.TargetPropertyName,
            IsConfigured = seq != null,
            SequenceName = seq?.SequenceName ?? canonicalName!,
            CurrentNumber = seq?.CurrentNumber ?? 1,
            NumberPadding = seq?.NumberPadding ?? config.DefaultNumberPadding,
            IncludeYear = seq?.IncludeYear ?? true,
            ResetYearly = seq?.ResetYearly ?? false,
            LastResetYear = seq?.LastResetYear ?? DateTime.UtcNow.Year,
            YearAfterNumber = seq?.YearAfterNumber ?? false,
            PrefixTemplate = seq != null ? seq.PrefixTemplate : NormalizeOptional(config.DefaultPrefixTemplate),
            SuffixTemplate = seq != null ? seq.SuffixTemplate : NormalizeOptional(config.DefaultSuffixTemplate),
            WrapSuffixInParentheses = seq?.WrapSuffixInParentheses ?? true,
            SecurityHashLength = (seq?.SecurityHashLength ?? SecurityHashLength.None).ToString(),
            AvailableHashLengths = Enum.GetNames<SecurityHashLength>(),
            HasDynamicPrefixOption = prefixField != null,
            DynamicPrefixField = prefixField,
            UseDynamicPrefix = seq != null && !string.IsNullOrWhiteSpace(seq.DynamicPrefixField),
            HasDynamicSuffixOption = suffixField != null,
            DynamicSuffixField = suffixField,
            UseDynamicSuffix = seq != null && !string.IsNullOrWhiteSpace(seq.DynamicSuffixField)
        });
    }

    [HttpPut("{entityKey}")]
    public IActionResult Put(string entityKey, [FromBody] UpdateDocumentSequenceSettingsRequest request)
    {
        if (request == null)
            return BadRequest(new { message = "İstek gövdesi boş olamaz." });

        using var objectSpace = _objectSpaceFactory.CreateObjectSpace<DocumentSequence>();

        var (_, canonicalName, config, error) = ResolveConfiguredEntity(objectSpace, entityKey);
        if (error != null)
            return error;

        if (request.CurrentNumber < 0)
            return BadRequest(new { message = "Sayaç değeri 0'dan küçük olamaz." });

        if (request.NumberPadding < 0 || request.NumberPadding > 20)
            return BadRequest(new { message = "Basamak sayısı 0 ile 20 arasında olmalıdır." });

        var prefix = NormalizeOptional(request.PrefixTemplate);
        if (prefix != null && prefix.Length > 100)
            return BadRequest(new { message = "PrefixTemplate en fazla 100 karakter olabilir." });

        var suffix = NormalizeOptional(request.SuffixTemplate);
        if (suffix != null && suffix.Length > 100)
            return BadRequest(new { message = "SuffixTemplate en fazla 100 karakter olabilir." });

        var sequenceName = NormalizeOptional(request.SequenceName);
        if (sequenceName != null && sequenceName.Length > 200)
            return BadRequest(new { message = "SequenceName en fazla 200 karakter olabilir." });

        var hashLength = SecurityHashLength.None;
        if (!string.IsNullOrWhiteSpace(request.SecurityHashLength))
        {
            if (!Enum.TryParse<SecurityHashLength>(request.SecurityHashLength.Trim(), true, out hashLength)
                || !Enum.IsDefined(hashLength))
            {
                return BadRequest(new { message = $"Geçersiz SecurityHashLength: '{request.SecurityHashLength}'." });
            }
        }

        var prefixField = NormalizeOptional(config!.DynamicPrefixField);
        if (request.UseDynamicPrefix && prefixField == null)
            return BadRequest(new { message = "Bu tablo için dinamik önek tanımlı değil." });

        var suffixField = NormalizeOptional(config.DynamicSuffixField);
        if (request.UseDynamicSuffix && suffixField == null)
            return BadRequest(new { message = "Bu tablo için dinamik sonek tanımlı değil." });

        var seq = objectSpace.FindObject<DocumentSequence>(
            CriteriaOperator.Parse("TargetTypeName = ?", canonicalName));

        if (seq == null)
        {
            seq = objectSpace.CreateObject<DocumentSequence>();
            seq.TargetTypeName = canonicalName!;
        }

        seq.TargetTypeName = canonicalName!;
        seq.TargetProperty = RefCodeConfigResolver.TargetPropertyName;
        seq.SequenceName = sequenceName ?? (string.IsNullOrWhiteSpace(seq.SequenceName) ? canonicalName! : seq.SequenceName);
        seq.CurrentNumber = request.CurrentNumber;
        seq.NumberPadding = request.NumberPadding;
        seq.IncludeYear = request.IncludeYear;
        seq.ResetYearly = request.ResetYearly;
        if (request.ResetYearly && seq.LastResetYear == null)
            seq.LastResetYear = DateTime.UtcNow.Year;
        seq.YearAfterNumber = request.YearAfterNumber;
        seq.PrefixTemplate = prefix;
        seq.SuffixTemplate = suffix;
        seq.WrapSuffixInParentheses = request.WrapSuffixInParentheses;
        seq.SecurityHashLength = hashLength;
        seq.DynamicPrefixField = request.UseDynamicPrefix ? prefixField : null;
        seq.DynamicSuffixField = request.UseDynamicSuffix ? suffixField : null;

        try
        {
            objectSpace.CommitChanges();
        }
        catch (UserFriendlyException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (ConstraintViolationException)
        {
            return Conflict(new { message = "Bu tablo için aynı anda başka bir numaratör kaydı oluşturuldu. Tekrar deneyiniz." });
        }

        return Get(canonicalName!);
    }

    private (Type? Type, string? CanonicalName, RefCodeConfigAttribute? Config, IActionResult? Error)
        ResolveConfiguredEntity(IObjectSpace objectSpace, string entityKey)
    {
        var configuredTypes = objectSpace.TypesInfo.PersistentTypes
            .Where(t =>
                t.IsPersistent
                && !t.IsAbstract
                && t.Type != null
                && RefCodeConfigResolver.IsConfiguredEntity(t.Type))
            .Select(t => t.Type!)
            .Distinct()
            .ToList();

        var matches = configuredTypes
            .Where(t =>
            {
                var canonical = RefCodeConfigResolver.GetCanonicalTargetTypeName(t, configuredTypes);
                return string.Equals(canonical, entityKey, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t.Name, entityKey, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t.FullName, entityKey, StringComparison.OrdinalIgnoreCase);
            })
            .ToList();

        if (matches.Count == 0)
            return (null, null, null, NotFound(new { message = $"'{entityKey}' için [RefCodeConfig] tanımı bulunamadı." }));

        if (matches.Count > 1)
            return (null, null, null, Conflict(new { message = $"'{entityKey}' birden fazla modülde bulunuyor; FullName kullanın." }));

        var targetType = matches[0];
        var canonicalName = RefCodeConfigResolver.GetCanonicalTargetTypeName(targetType, configuredTypes);
        var config = RefCodeConfigResolver.GetConfig(targetType)!;

        return (targetType, canonicalName, config, null);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class DocumentSequenceSettingsDto
{
    public string EntityKey { get; set; } = "";
    public string TargetProperty { get; set; } = RefCodeConfigResolver.TargetPropertyName;
    public bool IsConfigured { get; set; }
    public string SequenceName { get; set; } = "";
    public int CurrentNumber { get; set; }
    public int NumberPadding { get; set; }
    public bool IncludeYear { get; set; }
    public bool ResetYearly { get; set; }
    public int? LastResetYear { get; set; }
    public bool YearAfterNumber { get; set; }
    public string? PrefixTemplate { get; set; }
    public string? SuffixTemplate { get; set; }
    public bool WrapSuffixInParentheses { get; set; }
    public string SecurityHashLength { get; set; } = "None";
    public string[] AvailableHashLengths { get; set; } = Array.Empty<string>();
    public bool HasDynamicPrefixOption { get; set; }
    public string? DynamicPrefixField { get; set; }
    public bool UseDynamicPrefix { get; set; }
    public bool HasDynamicSuffixOption { get; set; }
    public string? DynamicSuffixField { get; set; }
    public bool UseDynamicSuffix { get; set; }
}

public sealed class UpdateDocumentSequenceSettingsRequest
{
    public string? SequenceName { get; set; }
    public int CurrentNumber { get; set; }
    public int NumberPadding { get; set; }
    public bool IncludeYear { get; set; }
    public bool ResetYearly { get; set; }
    public bool YearAfterNumber { get; set; }
    public string? PrefixTemplate { get; set; }
    public string? SuffixTemplate { get; set; }
    public bool WrapSuffixInParentheses { get; set; }
    public string? SecurityHashLength { get; set; }
    public bool UseDynamicPrefix { get; set; }
    public bool UseDynamicSuffix { get; set; }
}