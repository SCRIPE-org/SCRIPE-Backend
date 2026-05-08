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
/// WorkspaceGroups is populated when WorkspaceKey is null (Nexus layout / WorkspaceProvider).
/// MenuItems + Routes are populated when WorkspaceKey is set (legacy flat sidebar, backward compat).
/// WorkspaceStubs is populated by GET /Menus/my/workspaces — metadata only, no menu items.
/// </summary>
public sealed record MyMenuResponse(
    IReadOnlyList<MenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes,
    IReadOnlyList<WorkspaceMenuGroup>? WorkspaceGroups = null,
    IReadOnlyList<WorkspaceStub>? WorkspaceStubs = null
);

/// <summary>
/// A workspace group with its filtered menu tree.
/// Returned when GET /api/menus/my is called without a WorkspaceKey filter.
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
    IReadOnlyList<string> Routes
);

/// <summary>
/// Lightweight workspace metadata stub — no menu items.
/// Returned by GET /Menus/my/workspaces so the primary rail can render workspace icons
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
    string WorkspaceType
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
