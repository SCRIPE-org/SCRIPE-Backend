namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Authorized leaf menu item option with breadcrumb hierarchy for flat searchable landing target selection.
/// </summary>
/// <param name="WorkspaceKey">Owning workspace key.</param>
/// <param name="WorkspaceNameEn">Owning workspace English display name.</param>
/// <param name="WorkspaceNameAr">Owning workspace Arabic display name.</param>
/// <param name="ContextScope">Owning workspace context scope (<c>"Both"</c>, <c>"PlatformOnly"</c>, or <c>"TenantOnly"</c>).</param>
/// <param name="Slug">Stable programmatic slug of the leaf menu item.</param>
/// <param name="NameEn">Effective English display name (with tenant/user menu override applied if active).</param>
/// <param name="NameAr">Effective Arabic display name (with tenant/user menu override applied if active).</param>
/// <param name="Route">Normalized internal leaf route href.</param>
/// <param name="BreadcrumbEn">Ordered English ancestor group display labels from root group to immediate parent.</param>
/// <param name="BreadcrumbAr">Ordered Arabic ancestor group display labels from root group to immediate parent.</param>
public sealed record LandingTargetMenuItemDto(
    string WorkspaceKey,
    string WorkspaceNameEn,
    string WorkspaceNameAr,
    string ContextScope,
    string Slug,
    string NameEn,
    string NameAr,
    string Route,
    IReadOnlyList<string> BreadcrumbEn,
    IReadOnlyList<string> BreadcrumbAr
);
