using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using DevExpress.Data.Filtering;
using DevExpress.ExpressApp;
using FarosAPI.WebApi.Modules.CATALOG.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace FarosAPI.WebApi.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/catalog")]
    public class CatalogSeedController : ControllerBase
    {
        private readonly IObjectSpaceFactory _objectSpaceFactory;
        private readonly IWebHostEnvironment _env;

        public CatalogSeedController(IObjectSpaceFactory objectSpaceFactory, IWebHostEnvironment env)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _env = env;
        }

        [HttpPost("seed")]
        public IActionResult SeedFromPresets()
        {
            var filePath = Path.Combine(_env.ContentRootPath, "Config", "catalog-presets.json");
            if (!System.IO.File.Exists(filePath))
                return NotFound(new { message = "Config/catalog-presets.json bulunamadı." });

            var json = System.IO.File.ReadAllText(filePath);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var preset = JsonSerializer.Deserialize<CatalogPresetFile>(json, options);

            if (preset?.Items == null || preset.Items.Count == 0)
                return BadRequest(new { message = "Preset dosyasında yüklenecek kayıt yok." });

            using var os = _objectSpaceFactory.CreateObjectSpace<CatalogItem>();

            int added = 0;
            int skipped = 0;

            foreach (var row in preset.Items)
            {
                if (string.IsNullOrWhiteSpace(row.Code)) continue;

                var exists = os.FindObject<CatalogItem>(
                    CriteriaOperator.Parse("Code = ? And IsDeleted = false", row.Code.Trim()));

                if (exists != null)
                {
                    skipped++;
                    continue;
                }

                var item = os.CreateObject<CatalogItem>();
                item.Code = row.Code.Trim();
                item.Name = row.Name?.Trim();
                item.CategoryCode = row.CategoryCode?.Trim();
                item.FlagCode = row.FlagCode?.Trim();
                item.UnitCode = string.IsNullOrWhiteSpace(row.UnitCode) ? CatalogUnits.Service : row.UnitCode.Trim();
                item.IsOfficialFee = row.IsOfficialFee;
                item.DefaultSalePrice = row.DefaultSalePrice;
                item.DefaultCurrency = string.IsNullOrWhiteSpace(row.DefaultCurrency) ? "USD" : row.DefaultCurrency.Trim();
                item.Description = row.Description?.Trim();
                item.IsActive = true;

                added++;
            }

            if (added > 0)
                os.CommitChanges();

            return Ok(new
            {
                success = true,
                version = preset.Version,
                added,
                skipped,
                totalInPreset = preset.Items.Count
            });
        }

        private class CatalogPresetFile
        {
            public int Version { get; set; }
            public List<CatalogPresetItem> Items { get; set; } = new();
        }

        private class CatalogPresetItem
        {
            public string Code { get; set; }
            public string Name { get; set; }
            public string CategoryCode { get; set; }
            public string FlagCode { get; set; }
            public string UnitCode { get; set; }
            public bool IsOfficialFee { get; set; }
            public decimal? DefaultSalePrice { get; set; }
            public string DefaultCurrency { get; set; }
            public string Description { get; set; }
        }
    }
}