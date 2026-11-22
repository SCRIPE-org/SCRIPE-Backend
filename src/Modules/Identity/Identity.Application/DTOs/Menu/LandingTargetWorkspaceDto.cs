namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Authorized unlocked workspace option for landing target selection.
/// </summary>
/// <param name="WorkspaceKey">Stable workspace key (e.g. <c>"admin"</c>, <c>"crm"</c>, <c>"venue"</c>).</param>
/// <param name="WorkspaceNameEn">Localized English workspace display name.</param>
/// <param name="WorkspaceNameAr">Localized Arabic workspace display name.</param>
/// <param name="WorkspaceIcon">Optional Lucide icon name for the workspace.</param>
/// <param name="WorkspaceSortOrder">Display sort order of the workspace in the primary navigation rail.</param>
/// <param name="WorkspaceType">String representation of workspace classification (<c>"Admin"</c> or <c>"Module"</c>).</param>
/// <param name="ContextScope">String representation of workspace context scope (<c>"Both"</c>, <c>"PlatformOnly"</c>, or <c>"TenantOnly"</c>).</param>
/// <param name="EffectiveHomeRoute">Resolved effective home route within the requested scope, or <c>null</c> when no authorized visible leaf exists.</param>
public sealed record LandingTargetWorkspaceDto(
    string WorkspaceKey,
    string WorkspaceNameEn,
    string WorkspaceNameAr,
    string? WorkspaceIcon,
    int WorkspaceSortOrder,
    string WorkspaceType,
    string ContextScope,
    string? EffectiveHomeRoute
);
