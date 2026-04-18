namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Response DTO for menu items.
/// </summary>
public sealed record MenuItemResponse(
    string Id,
    string Slug,
    string NameEn,
    string NameAr,
    string? Href,
    string? Icon,
    int Order,
    string? Resource,
    ActionsDto? Actions,
    IReadOnlyList<MenuItemResponse> Children,
    bool IsActive = true,
    bool RequiresTenantContext = false,
    MenuItemOverrideInfo? UserOverride = null,
    MenuItemOverrideInfo? TenantOverride = null
);

/// <summary>
/// Granular action permissions for a resource.
/// </summary>
public sealed record ActionsDto(bool CanView, bool CanCreate, bool CanUpdate, bool CanDelete);

/// <summary>
/// Full menu response with routes.
/// </summary>
public sealed record MyMenuResponse(
    IReadOnlyList<MenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes
);

/// <summary>
/// Light override info attached to each menu item (admin view only).
/// Contains just enough data for the customize dialog and remove-override button.
/// </summary>
public sealed record MenuItemOverrideInfo(
    string Id,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    string? ParentMenuItemIdOverride,
    bool IsHidden
);

/// <summary>
/// Response DTO for menu overrides (used in admin tree to show override indicators).
/// Includes TenantId/AdminId so frontend can identify override ownership.
/// </summary>
public sealed record MenuOverrideDto(
    string Id,
    string MenuItemId,
    string? TenantId,
    string? AdminId,
    string Scope,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    string? ParentMenuItemIdOverride,
    bool IsHidden,
    DateTime CreatedAt
);
