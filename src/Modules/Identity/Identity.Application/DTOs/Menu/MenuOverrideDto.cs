namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Response DTO for menu overrides (used in user tree to show override indicators).
/// Includes TenantId/UserId so frontend can identify override ownership.
/// </summary>
public sealed record MenuOverrideDto(
    string Id,
    string MenuItemId,
    string? TenantId,
    string? UserId,
    string Scope,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    string? ParentMenuItemIdOverride,
    bool IsHidden,
    DateTime CreatedAt
);
