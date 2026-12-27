using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Workspace;

namespace Identity.Application.Queries.Workspace;

/// <summary>
/// Get all workspaces for user management.
/// SuperUser sees all (including disabled). Regular user sees only enabled.
/// </summary>
public sealed record GetAllWorkspacesQuery(bool IncludeDisabled = false)
    : IQuery<Result<IReadOnlyList<WorkspaceResponse>>>;
