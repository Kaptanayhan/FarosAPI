// Path: FarosAPI.WebApi/API/Menu/NavigationDtos.cs
using System;
using System.Collections.Generic;

namespace FarosAPI.WebApi.API.Menu
{
    public sealed class NavigationNodeDto
    {
        public string Key { get; set; }
        public string Title { get; set; }
        public string DefaultTitle { get; set; }
        public string RouteKey { get; set; }
        public string IconKey { get; set; }
        public string ItemKind { get; set; } = "item";
        public string ParentKey { get; set; }
        public int SortOrder { get; set; }
        public bool IsPinned { get; set; }
        public bool IsSystem { get; set; }
        public bool IsCustomGroup { get; set; }
        public bool IsNewFromCatalog { get; set; }
        public string ModuleCode { get; set; }
        public string RequiredScope { get; set; }
        public List<NavigationNodeDto> Children { get; set; } = new();
    }

    public sealed class NavigationResponseDto
    {
        public string CatalogSource { get; set; }
        public int LayoutVersion { get; set; }
        public bool IsTenantAdmin { get; set; }
        public string TenantName { get; set; }
        public List<NavigationNodeDto> MainMenu { get; set; } = new();
        public List<NavigationNodeDto> SettingsMenu { get; set; } = new();
    }

    public sealed class LeftMenuLayoutItemInput
    {
        public string Key { get; set; }
        public string ParentKey { get; set; }
        public int SortOrder { get; set; }
        public string CustomLabel { get; set; }
        public bool IsHidden { get; set; }
        public bool IsCustomGroup { get; set; }
        public string IconKey { get; set; }
    }

    public sealed class SaveLeftMenuRequest
    {
        public int? ExpectedVersion { get; set; }
        public List<LeftMenuLayoutItemInput> Items { get; set; } = new();
    }

    public sealed class LeftMenuEditorDto
    {
        public string CatalogSource { get; set; }
        public int LayoutVersion { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserName { get; set; }
        public List<NavigationNodeDto> AvailableItems { get; set; } = new();
        public List<NavigationNodeDto> MenuItems { get; set; } = new();
        public NavigationNodeDto PinnedFooterItem { get; set; }
        public List<NavigationNodeDto> PreviewMainMenu { get; set; } = new();
    }

    public sealed class TenantSubscribedModuleDto
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public bool IsCore { get; set; }
        public bool IsActive { get; set; }
        public bool IsSubscribed { get; set; }
        public int MenuItemCount { get; set; }
    }

    public sealed class CatalogMenuItemDto
    {
        public string Key { get; set; }
        public string ParentKey { get; set; }
        public string Title { get; set; }
        public string RouteKey { get; set; }
        public string MenuArea { get; set; }
        public string ItemKind { get; set; }
        public string IconKey { get; set; }
        public string RequiredScope { get; set; }
        public bool IsPinned { get; set; }
        public bool IsSystem { get; set; }
        public bool IsVisible { get; set; }
        public int SortOrder { get; set; }
    }

    public sealed class CatalogModuleDto
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public bool IsCore { get; set; }
        public bool IsActive { get; set; }
        public int SortOrder { get; set; }
        public List<CatalogMenuItemDto> MenuItems { get; set; } = new();
    }

    public sealed class CatalogSeedResultDto
    {
        public bool Success { get; set; }
        public int CreatedModules { get; set; }
        public int ExistingModules { get; set; }
        public int CreatedMenuItems { get; set; }
        public int ExistingMenuItems { get; set; }
        public int TotalModules { get; set; }
        public int TotalMenuItems { get; set; }
    }
}