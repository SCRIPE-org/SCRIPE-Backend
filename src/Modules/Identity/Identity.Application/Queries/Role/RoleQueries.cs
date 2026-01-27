using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get all roles with optional filtering
/// </summary>
public sealed record GetRolesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? TenantId = null
) : IQuery<PagedResult<RoleResponse>>;

/// <summary>
/// Get role by ID
/// </summary>
public sealed record GetRoleByIdQuery(string Id) : IQuery<RoleResponse>;

/// <summary>
/// Get role's permissions
/// </summary>
public sealed record GetRolePermissionsQuery(string RoleId) : IQuery<List<RolePermissionResponse>>;
