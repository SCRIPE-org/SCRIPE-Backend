using Identity.Application.Queries.Menu;

namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Full menu response with routes, descriptors, workspace groups, and resolved landing metadata.
/// MenuItems + Routes are populated when WorkspaceKey is provided or hydrated for the winning bootstrap workspace.
/// </summary>
public sealed record AuthorizedNavigationResponse(
    IReadOnlyList<MenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes,
    IReadOnlyList<WorkspaceMenuGroup> WorkspaceGroups = null!,
    IReadOnlyList<string>? AuthorizedRoutes = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? WorkspaceRouteMap = null,
    IReadOnlyList<AuthorizedRouteDescriptor>? RouteDescriptors = null,
    LandingResolutionDto? Landing = null
);
