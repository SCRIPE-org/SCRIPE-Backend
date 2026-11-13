using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get current authenticated principal's profile
/// </summary>
public sealed record GetCurrentPrincipalQuery() : IQuery<Result<AdminResponse>>;

/// <summary>
/// Get admin's assigned roles
/// </summary>
public sealed record GetAdminRolesQuery(string AdminId) : IQuery<Result<List<AdminRoleResponse>>>;
