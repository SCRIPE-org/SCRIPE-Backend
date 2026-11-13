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
    MenuItemOverrideInfo? TenantOverride = null,
    /// <summary>Encrypted Workspace DB Id. Null = item appears in all workspaces (legacy/global).</summary>
    string? WorkspaceId = null,
    /// <summary>True when seeded by a module provider — protects against accidental destructive edits.</summary>
    bool IsSystem = true
);

/// <summary>
/// Granular action permissions for a resource.
/// </summary>
public sealed record ActionsDto(bool CanView, bool CanCreate, bool CanUpdate, bool CanDelete);

/// <summary>
/// Full menu response with routes.
/// MenuItems + Routes are populated when WorkspaceKey is provided or fallback to the default workspace.
/// </summary>
public sealed record AuthorizedNavigationResponse(
    IReadOnlyList<MenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes,
    IReadOnlyList<WorkspaceMenuGroup> WorkspaceGroups = null!
);

/// <summary>
/// A workspace group with its filtered menu tree.
/// Returned when GET /api/v1/menus/navigation is called without a WorkspaceKey filter.
///
/// Field names use the workspace* prefix so the frontend NavigationMapper can
/// deserialise them directly without additional aliasing.
/// </summary>
public sealed record WorkspaceMenuGroup(
    /// <summary>Encrypted workspace DB Id (for frontend FK references in menu management).</summary>
    string WorkspaceId,
    /// <summary>Stable lowercase slug identifier (e.g. "admin", "crm").</summary>
    string WorkspaceKey,
    string WorkspaceNameEn,
    string WorkspaceNameAr,
    string? WorkspaceIcon,
    int WorkspaceSortOrder,
    int? ColorHue,
    double? ColorChroma,
    /// <summary>
    /// Workspace classification: "Admin" or "Module".
    /// Admin workspaces appear as icon buttons in the primary rail.
    /// Module workspaces appear as colored pills below the MODULES divider.
    /// Frontend uses this to drive the layout mode switch — no client heuristics needed.
    /// </summary>
    string WorkspaceType,
    IReadOnlyList<MenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes,
    /// <summary>
    /// True when this workspace is visible but the current tenant/user does NOT have a license for it.
    /// Frontend shows it as a locked card with an upgrade CTA. All locked workspaces have empty MenuItems/Routes.
    /// </summary>
    bool IsLocked = false,
    /// <summary>
    /// Context scope: "Both", "PlatformOnly", or "TenantOnly".
    /// Backend already filters by context, but frontend uses this for defensive double-filtering.
    /// </summary>
    string ContextScope = "Both",
    /// <summary>
    /// The workspace-specific home/landing page route for TENANT context
    /// (e.g. "/", "/crm", "/plugins/catalog").
    /// Frontend uses this for the Home button and workspace switch navigation when tenant is selected.
    /// Null means the frontend falls back to the first leaf-page in MenuItems.
    /// </summary>
    string? HomeRoute = null,
    /// <summary>
    /// The workspace-specific home/landing page route for PLATFORM context (no tenant selected).
    /// Examples: "/plugins/definitions" for Plugins, "/entitlements/billing-dashboard" for Billing.
    /// Null → falls back to HomeRoute.
    /// </summary>
    string? PlatformHomeRoute = null,
    /// <summary>True if the user has pinned this workspace to their primary rail.</summary>
    bool IsPinned = false,
    /// <summary>The order in which to display the pinned workspace.</summary>
    int? PinSortOrder = null,
    /// <summary>
    /// Number of menu items accessible to this admin in this workspace.
    /// Used by the Workspace Hub to show item counts on workspace cards.
    /// Only populated in the initial response (not JIT fetches).
    /// </summary>
    int AccessibleItemCount = 0
);

/// <summary>
/// Lightweight workspace metadata stub — no menu items.
/// Returned by GET /Menus/navigation/workspaces so the primary rail can render workspace icons
/// and names without loading any menu items (JIT loading pattern).
/// </summary>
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
    /// <summary>True when this workspace is visible but not licensed for the current tenant.</summary>
    bool IsLocked = false,
    /// <summary>
    /// Context scope: "Both", "PlatformOnly", or "TenantOnly".
    /// Backend already filters by context, but frontend uses this for defensive double-filtering.
    /// </summary>
    string ContextScope = "Both",
    /// <summary>The workspace home route for tenant context. Null = derive from first menu item.</summary>
    string? HomeRoute = null,
    /// <summary>The workspace home route for platform context (no tenant). Null = falls back to HomeRoute.</summary>
    string? PlatformHomeRoute = null,
    /// <summary>True if the user has pinned this workspace to their primary rail.</summary>
    bool IsPinned = false,
    /// <summary>The order in which to display the pinned workspace.</summary>
    int? PinSortOrder = null,
    /// <summary>
    /// Number of menu items accessible to this admin in this workspace.
    /// Used by the Workspace Hub to show item counts on workspace cards.
    /// </summary>
    int AccessibleItemCount = 0,
    /// <summary>
    /// Reason why the workspace is locked: "None", "SubscriptionRequired", or "TenantContextRequired".
    /// </summary>
    string LockReason = "None"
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
