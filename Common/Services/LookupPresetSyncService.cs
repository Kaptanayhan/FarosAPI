using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using DevExpress.Xpo;
using DevExpress.Xpo.DB;
using DevExpress.Xpo.Metadata;
using FarosAPI.WebApi.Common.Entities;
using FarosAPI.WebApi.HostAdmin.Host;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FarosAPI.WebApi.Common.Services;

public sealed class LookupPresetSyncService
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<LookupPresetSyncService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public LookupPresetSyncService(
        IConfiguration configuration,
        IWebHostEnvironment env,
        ILogger<LookupPresetSyncService> logger)
    {
        _configuration = configuration;
        _env = env;
        _logger = logger;
    }

    public void SyncAllTenants()
    {
        var presetPath = ResolvePresetFilePath();
        if (presetPath == null)
        {
            _logger.LogWarning("Config/lookup-presets.json bulunamadı; lookup seed atlandı.");
            return;
        }

        LookupPresetsFile presets;
        try
        {
            var json = File.ReadAllText(presetPath);
            presets = JsonSerializer.Deserialize<LookupPresetsFile>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "lookup-presets.json okunamadı: {Path}", presetPath);
            return;
        }

        if (presets == null || presets.Version <= 0)
        {
            _logger.LogWarning("lookup-presets.json geçersiz veya version <= 0.");
            return;
        }

        var hostCs = _configuration.GetConnectionString("ConnectionString");
        if (string.IsNullOrWhiteSpace(hostCs))
        {
            _logger.LogWarning("Host ConnectionString boş; lookup seed atlandı.");
            return;
        }

        var hostDict = new ReflectionDictionary();
        hostDict.GetDataStoreSchema(typeof(CustomTenant));
        var hostProvider = XpoDefault.GetConnectionProvider(hostCs, AutoCreateOption.None, out var hostDispose);

        try
        {
            using var hostLayer = new SimpleDataLayer(hostDict, hostProvider);
            using var hostUow = new UnitOfWork(hostLayer);

            var tenants = new XPQuery<CustomTenant>(hostUow)
                .Where(t => t.IsActive)
                .ToList();

            foreach (var tenant in tenants)
            {
                SyncSingleTenant(hostUow, tenant, presets);
            }
        }
        finally
        {
            DisposeAll(hostDispose);
        }
    }

    private void SyncSingleTenant(UnitOfWork hostUow, CustomTenant tenant, LookupPresetsFile presets)
    {
        var effectiveBusinessType = string.IsNullOrWhiteSpace(tenant.BusinessTypeTag)
            ? "General"
            : tenant.BusinessTypeTag.Trim();

        // Değişiklik yoksa pasif dur (tenant DB'ye bile bağlanma)
        if (tenant.LookupPresetVersion == presets.Version
            && string.Equals(tenant.LookupPresetBusinessType, effectiveBusinessType, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(tenant.ConnectionString))
        {
            _logger.LogWarning("Tenant '{Tenant}' için ConnectionString boş; lookup seed atlandı.", tenant.Name);
            return;
        }

        try
        {
            var items = ResolveEffectiveItems(presets, effectiveBusinessType);
            int added = 0;

            var tenantDict = new ReflectionDictionary();
            tenantDict.GetDataStoreSchema(typeof(LookupItem));
            var tenantProvider = XpoDefault.GetConnectionProvider(
                tenant.ConnectionString,
                AutoCreateOption.SchemaOnly,
                out var tenantDispose);

            try
            {
                using var tenantLayer = new SimpleDataLayer(tenantDict, tenantProvider);
                tenantLayer.UpdateSchema(false, new[] { tenantDict.GetClassInfo(typeof(LookupItem)) });
                using var tenantUow = new UnitOfWork(tenantLayer);

                var existingKeys = new HashSet<(string Category, string Code)>();
                using (var existing = new XPCollection<LookupItem>(tenantUow) { SelectDeleted = true })
                {
                    foreach (var row in existing)
                    {
                        var cat = NormalizeCategory(row.Category);
                        var code = NormalizeCode(row.Code);
                        if (cat.Length > 0 && code.Length > 0)
                            existingKeys.Add((cat, code));
                    }
                }

                foreach (var entry in items.Values)
                {
                    if (existingKeys.Contains((entry.Category, entry.Code)))
                        continue;

                    var entity = new LookupItem(tenantUow)
                    {
                        Category = Truncate(entry.Category, 60),
                        Code = Truncate(entry.Code, 60),
                        LabelTr = Truncate(entry.LabelTr, 150),
                        LabelEn = Truncate(entry.LabelEn, 150),
                        Color = Truncate(entry.Color, 30),
                        SortOrder = entry.SortOrder,
                        IsSystem = entry.IsSystem,
                        IsActive = entry.IsActive,
                        ParentCode = Truncate(entry.ParentCode, 60),
                        Description = Truncate(entry.Description, 300)
                    };

                    added++;
                }

                if (added > 0)
                    tenantUow.CommitChanges();
            }
            finally
            {
                DisposeAll(tenantDispose);
            }

            tenant.LookupPresetVersion = presets.Version;
            tenant.LookupPresetBusinessType = effectiveBusinessType;
            hostUow.CommitChanges();

            _logger.LogInformation(
                "Lookup seed tamamlandı -> Tenant: {Tenant}, İş Kolu: {BusinessType}, Sürüm: {Version}, Eklenen: {Added}",
                tenant.Name, effectiveBusinessType, presets.Version, added);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lookup seed başarısız -> Tenant: {Tenant}", tenant.Name);
        }
    }
    private Dictionary<(string Category, string Code), FlatPresetItem> ResolveEffectiveItems(
        LookupPresetsFile file,
        string businessTypeCode)
    {
        var result = new Dictionary<(string Category, string Code), FlatPresetItem>();

        if (file.CommonCategories != null)
            MergeCategories(file.CommonCategories, result);

        var map = (file.BusinessTypes ?? new List<BusinessTypePreset>())
            .Where(b => !string.IsNullOrWhiteSpace(b.Code))
            .ToDictionary(b => b.Code.Trim(), StringComparer.OrdinalIgnoreCase);

        if (!map.TryGetValue(businessTypeCode, out var current))
        {
            _logger.LogWarning(
                "lookup-presets.json içinde '{BusinessType}' tanımı yok; yalnızca commonCategories uygulandı.",
                businessTypeCode);
            return result;
        }

        var chain = new List<BusinessTypePreset>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (current != null && visited.Add(current.Code.Trim()))
        {
            chain.Add(current);
            if (!string.IsNullOrWhiteSpace(current.Extends) && map.TryGetValue(current.Extends.Trim(), out var parent))
                current = parent;
            else
                break;
        }

        // Önce üst iş kolu (extends), sonra alt iş kolu uygula
        chain.Reverse();
        foreach (var bt in chain)
        {
            if (bt.Categories != null)
                MergeCategories(bt.Categories, result);
        }

        return result;
    }

    private static void MergeCategories(
        Dictionary<string, List<PresetItem>> categories,
        Dictionary<(string Category, string Code), FlatPresetItem> target)
    {
        foreach (var pair in categories)
        {
            var category = NormalizeCategory(pair.Key);
            if (category.Length == 0 || pair.Value == null)
                continue;

            FlattenItems(category, null, pair.Value, target);
        }
    }

    private static void FlattenItems(
        string category,
        string parentCode,
        List<PresetItem> items,
        Dictionary<(string Category, string Code), FlatPresetItem> target)
    {
        foreach (var item in items)
        {
            var code = NormalizeCode(item.Code);
            if (code.Length == 0)
                continue;

            target[(category, code)] = new FlatPresetItem
            {
                Category = category,
                Code = code,
                LabelTr = string.IsNullOrWhiteSpace(item.LabelTr) ? code : item.LabelTr.Trim(),
                LabelEn = string.IsNullOrWhiteSpace(item.LabelEn) ? item.LabelTr?.Trim() : item.LabelEn.Trim(),
                Color = item.Color?.Trim(),
                SortOrder = item.SortOrder ?? 10,
                IsSystem = item.IsSystem ?? false,
                IsActive = item.IsActive ?? true,
                ParentCode = parentCode,
                Description = item.Description?.Trim()
            };

            if (item.Children != null && item.Children.Count > 0)
                FlattenItems(category, code, item.Children, target);
        }
    }

    private string ResolvePresetFilePath()
    {
        var candidates = new[]
        {
            Path.Combine(_env.ContentRootPath, "Config", "lookup-presets.json"),
            Path.Combine(AppContext.BaseDirectory, "Config", "lookup-presets.json")
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    private static string NormalizeCategory(string value)
        => (value ?? string.Empty).Trim().ToUpperInvariant();

    private static string NormalizeCode(string value)
        => (value ?? string.Empty).Trim().ToUpperInvariant().Replace(" ", "_");

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static void DisposeAll(IDisposable[] items)
    {
        if (items == null) return;
        foreach (var item in items)
            item?.Dispose();
    }

    private sealed class LookupPresetsFile
    {
        public int Version { get; set; }
        public Dictionary<string, List<PresetItem>> CommonCategories { get; set; }
        public List<BusinessTypePreset> BusinessTypes { get; set; }
    }

    private sealed class BusinessTypePreset
    {
        public string Code { get; set; }
        public string Label { get; set; }
        public string Extends { get; set; }
        public Dictionary<string, List<PresetItem>> Categories { get; set; }
    }

    private sealed class PresetItem
    {
        public string Code { get; set; }
        public string LabelTr { get; set; }
        public string LabelEn { get; set; }
        public string Color { get; set; }
        public int? SortOrder { get; set; }
        public bool? IsSystem { get; set; }
        public bool? IsActive { get; set; }
        public string Description { get; set; }
        public List<PresetItem> Children { get; set; }
    }

    private sealed class FlatPresetItem
    {
        public string Category { get; set; }
        public string Code { get; set; }
        public string LabelTr { get; set; }
        public string LabelEn { get; set; }
        public string Color { get; set; }
        public int SortOrder { get; set; }
        public bool IsSystem { get; set; }
        public bool IsActive { get; set; }
        public string ParentCode { get; set; }
        public string Description { get; set; }
    }
}