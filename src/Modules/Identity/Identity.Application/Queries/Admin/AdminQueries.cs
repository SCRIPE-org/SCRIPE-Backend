using AstraFlow.Mediator;
using Identity.Application.DTOs.Admin;
using Core.Application.Common;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get current logged-in admin's profile
/// </summary>
public sealed record GetCurrentAdminQuery() : IRequest<Result<AdminResponse>>;

/// <summary>
/// Get admin's assigned roles
/// </summary>
public sealed record GetAdminRolesQuery(string AdminId) : IRequest<Result<List<AdminRoleResponse>>>;
