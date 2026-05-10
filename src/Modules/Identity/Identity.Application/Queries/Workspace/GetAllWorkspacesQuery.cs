using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Workspace;

namespace Identity.Application.Queries.Workspace;

/// <summary>
/// Get all workspaces for admin management.
/// SuperAdmin sees all (including disabled). Regular admin sees only enabled.
/// </summary>
public sealed record GetAllWorkspacesQuery(bool IncludeDisabled = false)
    : IQuery<IReadOnlyList<WorkspaceResponse>>;
