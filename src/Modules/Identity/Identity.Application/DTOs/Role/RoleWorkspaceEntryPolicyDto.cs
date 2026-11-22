namespace Identity.Application.DTOs.Role;

/// <summary>
/// Per-workspace role entry policy DTO returned by <c>GET</c> and <c>PUT /api/v1/roles/{id}/workspace-entries</c>.
/// </summary>
/// <param name="WorkspaceKey">Canonical workspace key.</param>
/// <param name="Target">Normalized <c>menu:&lt;slug&gt;</c> target token.</param>
/// <param name="MenuItemSlug">Configured leaf menu item slug.</param>
/// <param name="MenuItemNameEn">English leaf display name.</param>
/// <param name="MenuItemNameAr">Arabic leaf display name.</param>
/// <param name="Route">Normalized internal leaf route.</param>
/// <param name="IsEnforced">Whether non-Super-Admin personal workspace overrides are overridden by this rule.</param>
/// <param name="IsStale">True when the role lacks permissions or the menu item/workspace is inactive/relocated.</param>
public sealed record RoleWorkspaceEntryPolicyDto(
    string WorkspaceKey,
    string Target,
    string MenuItemSlug,
    string MenuItemNameEn,
    string MenuItemNameAr,
    string Route,
    bool IsEnforced,
    bool IsStale = false
);
