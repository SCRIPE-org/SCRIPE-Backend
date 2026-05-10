using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get current logged-in admin's profile
/// </summary>
public sealed record GetCurrentAdminQuery() : IQuery<AdminResponse>;

/// <summary>
/// Get admin's assigned roles
/// </summary>
public sealed record GetAdminRolesQuery(string AdminId) : IQuery<List<AdminRoleResponse>>;
