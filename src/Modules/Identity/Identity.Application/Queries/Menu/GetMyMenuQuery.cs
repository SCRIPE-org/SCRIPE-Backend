using AstraFlow.Mediator;
using Identity.Application.DTOs.Menu;
using Identity.Application.DTOs.Workspace;
using Core.Application.Common;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get menu items for the current authenticated admin.
/// When WorkspaceKey is null → returns workspace-grouped response (Nexus layout / WorkspaceProvider).
/// When WorkspaceKey is set → returns only that workspace's menu tree (legacy flat sidebar).
/// </summary>
public sealed record GetMyMenuQuery(string? WorkspaceKey = null) : IRequest<Result<MyMenuResponse>>;
