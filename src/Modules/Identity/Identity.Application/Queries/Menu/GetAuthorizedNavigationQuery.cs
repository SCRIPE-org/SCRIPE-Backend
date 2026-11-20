using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Application.DTOs.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get menu items for the current authenticated admin.
/// When WorkspaceKey is null → returns workspace-grouped response (Nexus layout / WorkspaceProvider).
/// When WorkspaceKey is set → returns only that workspace's menu tree (legacy flat sidebar).
/// </summary>
public sealed record GetAuthorizedNavigationQuery(string? WorkspaceKey = null)
    : IQuery<Result<AuthorizedNavigationResponse>>;
