namespace Identity.Application.DTOs.Workspace;

/// <summary>
/// Lightweight workspace response for the primary rail and workspace list.
/// </summary>
public sealed record WorkspaceResponse(
    string Id,
    string Key,
    string NameEn,
    string NameAr,
    string? Icon,
    int SortOrder,
    bool IsSystem,
    bool IsEnabled,
    int? ColorHue,
    double? ColorChroma,
    int MenuItemCount
);

/// <summary>
/// Full workspace response including the menu tree for that workspace.
/// Used by GET /api/workspaces/my — returns workspaces with their menus grouped.
/// </summary>
public sealed record WorkspaceWithMenuResponse(
    string Key,
    string NameEn,
    string NameAr,
    string? Icon,
    int? ColorHue,
    double? ColorChroma,
    IReadOnlyList<WorkspaceMenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes
);

/// <summary>
/// Menu item response inside a workspace-grouped menu (lighter — no nested workspace context).
/// </summary>
public sealed record WorkspaceMenuItemResponse(
    string Id,
    string Slug,
    string NameEn,
    string NameAr,
    string? Href,
    string? Icon,
    int Order,
    string? Resource,
    WorkspaceActionsDto? Actions,
    IReadOnlyList<WorkspaceMenuItemResponse> Children
);

/// <summary>
/// Granular action permissions for a resource inside a workspace-grouped menu.
/// </summary>
public sealed record WorkspaceActionsDto(
    bool CanView,
    bool CanCreate,
    bool CanUpdate,
    bool CanDelete
);

/// <summary>
/// Full workspace-aware menu response returned by GET /api/v1/menus/navigation.
/// Includes per-workspace menu trees and a flat allRoutes list for the route guard.
/// </summary>
public sealed record WorkspaceAwareMenuResponse(
    IReadOnlyList<WorkspaceWithMenuResponse> Workspaces,
    IReadOnlyList<string> AllRoutes
);
