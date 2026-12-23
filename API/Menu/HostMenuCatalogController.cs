// Path: FarosAPI.WebApi/API/Menu/HostMenuCatalogController.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.MultiTenancy;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using FarosAPI.WebApi.BusinessObjects;
using FarosAPI.WebApi.Services.Menu;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace FarosAPI.WebApi.API.Menu
{
    [ApiController]
    [Authorize]
    [Route("api/admin/catalog")]
    public class HostMenuCatalogController : ControllerBase
    {
        private readonly INonSecuredObjectSpaceFactory _objectSpaceFactory;
        private readonly ITenantProvider _tenantProvider;
        private readonly IConfiguration _configuration;

        public HostMenuCatalogController(
            INonSecuredObjectSpaceFactory objectSpaceFactory,
            ITenantProvider tenantProvider,
            IConfiguration configuration)
        {
            _objectSpaceFactory = objectSpaceFactory;
            _tenantProvider = tenantProvider;
            _configuration = configuration;
        }

        private bool TryAuthorizeHostAdmin(out ActionResult errorResult)
        {
            errorResult = null;

            if (_tenantProvider?.TenantId.HasValue == true)
            {
                errorResult = StatusCode(StatusCodes.Status403Forbidden, new
                {
                    Code = "HOST_ADMIN_CONTEXT",
                    Message = "Bu işlem yalnızca Host Admin oturumu ile yapılabilir."
                });
                return false;
            }

            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(claim, out var userId))
            {
                errorResult = Unauthorized();
                return false;
            }

            using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<ApplicationUser>();
            var user = os.GetObjectByKey<ApplicationUser>(userId);
            bool isAdmin = user != null && user.IsActive && user.Roles.Any(r =>
                r != null && (
                    r.IsAdministrative ||
                    string.Equals(r.Name, "Administrators", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(r.Name, "Admin", StringComparison.OrdinalIgnoreCase)));

            if (!isAdmin)
            {
                errorResult = StatusCode(StatusCodes.Status403Forbidden, new
                {
                    Code = "HOST_ADMIN_CONTEXT",
                    Message = "Bu işlem yalnızca Host Admin yetkisi ile yapılabilir."
                });
                return false;
            }

            return true;
        }

        [HttpGet("modules")]
        public ActionResult<List<CatalogModuleDto>> GetCatalogModules()
        {
            if (!TryAuthorizeHostAdmin(out var err)) return err;
            return Ok(HostMenuCatalogService.GetAllCatalogModules(_configuration));
        }

        [HttpPost("seed-defaults")]
        public ActionResult<CatalogSeedResultDto> SeedDefaults()
        {
            if (!TryAuthorizeHostAdmin(out var err)) return err;
            return Ok(HostMenuCatalogService.SeedDefaults(_configuration));
        }
    }
}