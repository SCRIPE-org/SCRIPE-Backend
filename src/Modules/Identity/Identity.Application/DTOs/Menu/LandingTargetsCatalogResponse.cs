namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Lazy flat catalog of authorized landing target workspaces and leaf routes for the current user and scope mode.
/// Returned by <c>GET /api/v1/menus/navigation/landing-targets</c>.
/// </summary>
/// <param name="ScopeMode">Normalized scope filter applied to the catalog (<c>current_context</c>, <c>platform_role</c>, or <c>tenant_role</c>).</param>
/// <param name="ContextKey">Active context identifier (<c>"platform"</c> or canonical tenant GUID).</param>
/// <param name="OverviewAuthorized">True when the caller is authorized to land on the overview route (<c>/overview</c>) in the requested scope.</param>
/// <param name="Workspaces">Authorized, unlocked workspaces eligible as landing targets.</param>
/// <param name="Items">Flat list of authorized, sidebar-visible leaf menu items in canonical tree sort order with localized breadcrumbs.</param>
public sealed record LandingTargetsCatalogResponse(
    string ScopeMode,
    string ContextKey,
    bool OverviewAuthorized,
    IReadOnlyList<LandingTargetWorkspaceDto> Workspaces,
    IReadOnlyList<LandingTargetMenuItemDto> Items
);
