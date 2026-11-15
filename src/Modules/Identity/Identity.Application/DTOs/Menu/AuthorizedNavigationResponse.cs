namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Full menu response with routes.
/// MenuItems + Routes are populated when WorkspaceKey is provided or fallback to the default workspace.
/// </summary>
public sealed record AuthorizedNavigationResponse(
    IReadOnlyList<MenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes,
    IReadOnlyList<WorkspaceMenuGroup> WorkspaceGroups = null!
);
