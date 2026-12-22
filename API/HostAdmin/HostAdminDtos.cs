// Path: FarosAPI.WebApi/API/HostAdmin/HostAdminDtos.cs
using System;
using System.Collections.Generic;

namespace FarosAPI.WebApi.API.HostAdmin
{
    public class MeContextDto
    {
        public bool IsHostAdmin { get; set; }
        public Guid? TenantId { get; set; }
        public string TenantName { get; set; }
        public string UserEmail { get; set; }
        public string DefaultLanguage { get; set; } = "tr";
        public string TimeZoneId { get; set; } = "Europe/Istanbul";
    }

    public class TenantModuleSubscriptionDto
    {
        public Guid Oid { get; set; }
        public Guid TenantId { get; set; }
        public Guid ModuleId { get; set; }
        public string ModuleCode { get; set; }
        public string ModuleName { get; set; }
        public bool IsActive { get; set; }
    }

    public class TenantModuleSubscriptionRequest
    {
        public Guid ModuleId { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class CustomTenantDto
    {
        public Guid Oid { get; set; }
        public string Name { get; set; }
        public bool IsActive { get; set; }
        public bool IsDemo { get; set; }
        public DateTime? SubscriptionEndsOnUtc { get; set; }
        public string BusinessTypeTag { get; set; }
        public string BusinessTypeLabel { get; set; }
        public string DefaultLanguage { get; set; }
        public string TimeZoneId { get; set; }
        public string DriveRootFolderUrl { get; set; }
        public string DriveRootFolderId { get; set; }
        public string DriveOpenUrl { get; set; }
        public bool DriveAutoSync { get; set; }
        public string DatabaseName { get; set; }
        public string DatabaseServer { get; set; }
        public bool HasConnectionString { get; set; }
        public List<TenantModuleSubscriptionDto> ModuleSubscriptions { get; set; } = new();
    }

    public class CustomTenantUpsertRequest
    {
        public string Name { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsDemo { get; set; }
        public DateTime? SubscriptionEndsOnUtc { get; set; }
        public string BusinessTypeTag { get; set; }
        public string DefaultLanguage { get; set; } = "tr";
        public string TimeZoneId { get; set; } = "Europe/Istanbul";
        public string DriveRootFolderUrl { get; set; }
        public string DriveRootFolderId { get; set; }
        public bool DriveAutoSync { get; set; }

        // İkisi de opsiyoneldir. ConnectionString yalnızca yazma amaçlıdır (yanıtta dönmez).
        public string DatabaseName { get; set; }
        public string ConnectionString { get; set; }
    }

    public class MenuItemDefinitionDto
    {
        public Guid Oid { get; set; }
        public Guid ModuleId { get; set; }
        public string Key { get; set; }
        public string ParentKey { get; set; }
        public string Title { get; set; }
        public string RouteKey { get; set; }
        public bool IsVisible { get; set; }
        public int SortOrder { get; set; }
    }

    public class MenuItemDefinitionUpsertRequest
    {
        public Guid ModuleId { get; set; }
        public string Key { get; set; }
        public string ParentKey { get; set; }
        public string Title { get; set; }
        public string RouteKey { get; set; }
        public bool IsVisible { get; set; } = true;
        public int SortOrder { get; set; }
    }

    public class ModuleDefinitionDto
    {
        public Guid Oid { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public bool IsActive { get; set; }
        public int SortOrder { get; set; }
        public List<MenuItemDefinitionDto> MenuItems { get; set; } = new();
    }

    public class ModuleDefinitionUpsertRequest
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public bool IsActive { get; set; } = true;
        public int SortOrder { get; set; }
    }

    public class HostGoogleCredentialDto
    {
        public Guid Oid { get; set; }
        public string CredentialName { get; set; }
        public Guid? TenantId { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; }
        public bool HasFile { get; set; }
        public string FileName { get; set; }
        public int? FileSize { get; set; }
        public string Notes { get; set; }
    }

    public class HostGoogleCredentialUpsertRequest
    {
        public string CredentialName { get; set; }
        public Guid? TenantId { get; set; }
        public bool IsDefault { get; set; } = true;
        public bool IsActive { get; set; } = true;
        public string Notes { get; set; }
    }
}