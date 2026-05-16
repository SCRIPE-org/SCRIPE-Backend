using AstraFlow.Mediator;
using Identity.Application.DTOs.Workspace;
using Core.Application.Common;

namespace Identity.Application.Queries.Workspace;

/// <summary>
/// Get all workspaces for admin management.
/// SuperAdmin sees all (including disabled). Regular admin sees only enabled.
/// </summary>
public sealed record GetAllWorkspacesQuery(bool IncludeDisabled = false)
    : IRequest<Result<IReadOnlyList<WorkspaceResponse>>>;
