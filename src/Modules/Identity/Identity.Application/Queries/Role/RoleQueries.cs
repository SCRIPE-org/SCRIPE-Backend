using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get all roles with optional filtering
/// </summary>
public sealed record GetRolesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? TenantId = null,
    bool Strict = false
) : IQuery<PagedResult<RoleResponse>>;

/// <summary>
/// Get roles belonging to the current user's tenant
/// - If TenantId == null (super admin): returns roles where TenantId == null
/// - Else: returns roles where TenantId == currentUser.TenantId
/// </summary>
public sealed record GetMyTenantRolesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<RoleListItemResponse>>;

/// <summary>
/// Get available permissions that can be assigned to roles in current user's tenant
/// - If super admin: returns all permissions
/// - Else: returns current tenant's available permissions
/// </summary>
public sealed record GetMyTenantAvailablePermissionsQuery(
    string? Category = null
) : IQuery<List<PermissionResponse>>;

/// <summary>
/// Get role by ID
/// </summary>
public sealed record GetRoleByIdQuery(string Id) : IQuery<RoleResponse>;

/// <summary>
/// Get role's permissions
/// </summary>
public sealed record GetRolePermissionsQuery(string RoleId) : IQuery<List<RolePermissionResponse>>;

