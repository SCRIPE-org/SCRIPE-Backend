namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Lightweight workspace metadata stub — no menu items.
/// Returned by GET /Menus/navigation/workspaces so the primary rail can render workspace icons
/// and names without loading any menu items (JIT loading pattern).
/// </summary>
/// <param name="WorkspaceId">Encrypted identifier of the workspace.</param>
/// <param name="WorkspaceKey">Stable lowercase slug key identifying the workspace.</param>
/// <param name="WorkspaceNameEn">English display name of the workspace.</param>
/// <param name="WorkspaceNameAr">Arabic display name of the workspace.</param>
/// <param name="WorkspaceIcon">Lucide icon name for the workspace.</param>
/// <param name="WorkspaceSortOrder">Display sort order of the workspace.</param>
/// <param name="ColorHue">Optional OKLCH hue value for module workspace badge styling.</param>
/// <param name="ColorChroma">Optional OKLCH chroma value for module workspace badge styling.</param>
/// <param name="WorkspaceType">Workspace classification (Admin or Module).</param>
/// <param name="IsLocked">True when this workspace is visible but not licensed for the current tenant.</param>
/// <param name="ContextScope">Context scope: "Both", "PlatformOnly", or "TenantOnly". Backend already filters by context, but frontend uses this for defensive double-filtering.</param>
/// <param name="HomeRoute">The workspace home route for tenant context. Null = derive from first menu item.</param>
/// <param name="PlatformHomeRoute">The workspace home route for platform context (no tenant). Null = falls back to HomeRoute.</param>
/// <param name="IsPinned">True if the user has pinned this workspace to their primary rail.</param>
/// <param name="PinSortOrder">The order in which to display the pinned workspace.</param>
/// <param name="AccessibleItemCount">Number of menu items accessible to this admin in this workspace. Used by the Workspace Hub to show item counts on workspace cards.</param>
/// <param name="LockReason">Reason why the workspace is locked: "None", "SubscriptionRequired", or "TenantContextRequired".</param>
/// <param name="EffectiveHomeRoute">Authorization-verified effective home route for the active context, or null when locked or unavailable.</param>
public sealed record WorkspaceStub(
    string WorkspaceId,
    string WorkspaceKey,
    string WorkspaceNameEn,
    string WorkspaceNameAr,
    string? WorkspaceIcon,
    int WorkspaceSortOrder,
    int? ColorHue,
    double? ColorChroma,
    string WorkspaceType,
    bool IsLocked = false,
    string ContextScope = "Both",
    string? HomeRoute = null,
    string? PlatformHomeRoute = null,
    bool IsPinned = false,
    int? PinSortOrder = null,
    int AccessibleItemCount = 0,
    string LockReason = "None",
    string? EffectiveHomeRoute = null,
    string? EffectiveHomeSource = null,
    string? EffectiveHomeMenuSlug = null,
    string? EffectiveHomeLabelEn = null,
    string? EffectiveHomeLabelAr = null,
    bool IsEffectiveHomeEnforced = false,
    string? EnforcingRoleName = null
);
