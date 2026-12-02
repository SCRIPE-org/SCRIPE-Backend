namespace Identity.Application.DTOs.Menu;

/// <summary>
/// A workspace group with its filtered menu tree.
/// Returned when GET /api/v1/menus/navigation is called without a WorkspaceKey filter.
///
/// Field names use the workspace* prefix so the frontend NavigationMapper can
/// deserialise them directly without additional aliasing.
/// </summary>
/// <param name="WorkspaceId">Encrypted workspace DB Id (for frontend FK references in menu management).</param>
/// <param name="WorkspaceKey">Stable lowercase slug identifier (e.g. "admin", "crm").</param>
/// <param name="WorkspaceNameEn">English display name of the workspace.</param>
/// <param name="WorkspaceNameAr">Arabic display name of the workspace.</param>
/// <param name="WorkspaceIcon">Lucide icon name for the workspace.</param>
/// <param name="WorkspaceSortOrder">Display sort order of the workspace.</param>
/// <param name="ColorHue">Optional OKLCH hue value for module workspace badge styling.</param>
/// <param name="ColorChroma">Optional OKLCH chroma value for module workspace badge styling.</param>
/// <param name="WorkspaceType">Workspace classification: "Admin" or "Module". Admin workspaces appear as icon buttons in the primary rail. Module workspaces appear as colored pills below the MODULES divider. Frontend uses this to drive the layout mode switch — no client heuristics needed.</param>
/// <param name="MenuItems">Authorized menu tree items for the workspace.</param>
/// <param name="Routes">Flattened authorized route paths belonging to the workspace.</param>
/// <param name="IsLocked">True when this workspace is visible but the current tenant/user does NOT have a license for it. Frontend shows it as a locked card with an upgrade CTA. All locked workspaces have empty MenuItems/Routes.</param>
/// <param name="ContextScope">Context scope: "Both", "PlatformOnly", or "TenantOnly". Backend already filters by context, but frontend uses this for defensive double-filtering.</param>
/// <param name="HomeRoute">The workspace-specific home/landing page route for TENANT context (e.g. "/", "/crm", "/plugins/catalog"). Frontend uses this for the Home button and workspace switch navigation when tenant is selected. Null means the frontend falls back to the first leaf-page in MenuItems.</param>
/// <param name="PlatformHomeRoute">The workspace-specific home/landing page route for PLATFORM context (no tenant selected). Examples: "/plugins/definitions" for Plugins, "/entitlements/billing-dashboard" for Billing. Null → falls back to HomeRoute.</param>
/// <param name="IsPinned">True if the user has pinned this workspace to their primary rail.</param>
/// <param name="PinSortOrder">The order in which to display the pinned workspace.</param>
/// <param name="AccessibleItemCount">Number of menu items accessible to this admin in this workspace. Used by the Workspace Hub to show item counts on workspace cards. Only populated in the initial response (not JIT fetches).</param>
/// <param name="IsEffectiveHomeEnforced">True when the workspace entry page is currently enforced by a role policy.</param>
/// <param name="EnforcingRoleName">Display name of the enforcing role, if applicable.</param>
/// <param name="LockReason">Reason why the workspace is locked: "None", "SubscriptionRequired", or "TenantContextRequired".</param>
public sealed record WorkspaceMenuGroup(
    string WorkspaceId,
    string WorkspaceKey,
    string WorkspaceNameEn,
    string WorkspaceNameAr,
    string? WorkspaceIcon,
    int WorkspaceSortOrder,
    int? ColorHue,
    double? ColorChroma,
    string WorkspaceType,
    IReadOnlyList<MenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes,
    bool IsLocked = false,
    string ContextScope = "Both",
    string? HomeRoute = null,
    string? PlatformHomeRoute = null,
    bool IsPinned = false,
    int? PinSortOrder = null,
    int AccessibleItemCount = 0,
    string? EffectiveHomeRoute = null,
    string? EffectiveHomeSource = null,
    string? EffectiveHomeMenuSlug = null,
    string? EffectiveHomeLabelEn = null,
    string? EffectiveHomeLabelAr = null,
    bool IsEffectiveHomeEnforced = false,
    string? EnforcingRoleName = null,
    string LockReason = "None"
);
