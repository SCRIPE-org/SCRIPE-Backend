namespace Identity.Application.DTOs.Workspace;

/// <summary>
/// Full workspace-aware menu response returned by GET /api/v1/menus/navigation.
/// Includes per-workspace menu trees and a flat allRoutes list for the route guard.
/// </summary>
public sealed record WorkspaceAwareMenuResponse(
    IReadOnlyList<WorkspaceWithMenuResponse> Workspaces,
    IReadOnlyList<string> AllRoutes
);
