using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Query for <c>GET /api/v1/roles/{id}/workspace-entries</c>.
/// </summary>
/// <param name="RoleId">Encrypted role ID.</param>
public sealed record GetRoleWorkspaceEntriesQuery(string RoleId)
    : IQuery<Result<List<RoleWorkspaceEntryPolicyDto>>>;
