namespace Identity.Application.DTOs.Menu;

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
