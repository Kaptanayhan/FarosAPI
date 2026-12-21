// Path: FarosAPI.WebApi/API/MeContextController.cs
using System;
using System.Linq;
using System.Security.Claims;
using DevExpress.ExpressApp;
using DevExpress.ExpressApp.MultiTenancy;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using FarosAPI.WebApi.API.HostAdmin;
using FarosAPI.WebApi.HostAdmin.Host;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FarosAPI.WebApi.API
{
    [ApiController]
    [Authorize]
    [Route("api/me")]
    public class MeContextController : ControllerBase
    {
        private readonly ITenantProvider _tenantProvider;
        private readonly INonSecuredObjectSpaceFactory _objectSpaceFactory;

        public MeContextController(
            ITenantProvider tenantProvider,
            INonSecuredObjectSpaceFactory objectSpaceFactory)
        {
            _tenantProvider = tenantProvider;
            _objectSpaceFactory = objectSpaceFactory;
        }

        [HttpGet("context")]
        public ActionResult<MeContextDto> GetContext()
        {
            var tenantClaim = User.FindFirst("TenantId")?.Value;
            Guid? tenantId = _tenantProvider?.TenantId;
            if (!tenantId.HasValue && Guid.TryParse(tenantClaim, out var parsedTenantId))
                tenantId = parsedTenantId;

            bool isHostAdmin = false;
            if (!tenantId.HasValue)
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (Guid.TryParse(userIdClaim, out var userId))
                {
                    using var os = _objectSpaceFactory.CreateNonSecuredObjectSpace<PermissionPolicyUser>();
                    var user = os.GetObjectByKey<PermissionPolicyUser>(userId);
                    isHostAdmin = user != null && user.IsActive && user.Roles.Any(r =>
                        r.IsAdministrative ||
                        string.Equals(r.Name, "Administrators", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(r.Name, "Admin", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(r.Name, "HostAdmin", StringComparison.OrdinalIgnoreCase));
                }
            }

            var tenantObj = _tenantProvider?.TenantObject as CustomTenant;

            return Ok(new MeContextDto
            {
                IsHostAdmin = isHostAdmin,
                TenantId = tenantId,
                TenantName = tenantObj?.Name ?? _tenantProvider?.TenantName,
                UserEmail = User.FindFirst(ClaimTypes.Email)?.Value
                            ?? User.FindFirst("email")?.Value
                            ?? User.Identity?.Name,
                DefaultLanguage = tenantObj?.DefaultLanguage ?? "tr",
                TimeZoneId = tenantObj?.TimeZoneId ?? "Europe/Istanbul"
            });
        }
    }
}