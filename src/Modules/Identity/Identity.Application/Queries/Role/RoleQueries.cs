using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get all roles with optional filtering (paginated — NOT cached)
/// </summary>
public sealed record GetRolesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? TenantId = null,
    bool Strict = false
) : IQuery<Result<PagedResult<RoleListItemResponse>>>;

/// <summary>
/// Get roles belonging to the current user's tenant (paginated — NOT cached)
/// </summary>
public sealed record GetCurrentTenantRolesQuery(int Page = 1, int PageSize = 20, string? Search = null)
    : IQuery<Result<PagedResult<RoleListItemResponse>>>;

/// <summary>
/// Get available permissions that can be assigned to roles in current user's tenant
/// </summary>
public sealed record GetCurrentTenantAvailablePermissionsQuery(string? Category = null)
    : IQuery<Result<List<PermissionResponse>>>;

/// <summary>
/// Get role by ID — cached for 10 minutes
/// </summary>
public sealed record GetRoleByIdQuery(string Id) : IQuery<Result<RoleResponse>>, ICacheable
{
    public string CacheKey => $"Roles:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}

/// <summary>
/// Get role's permissions — cached for 10 minutes
/// </summary>
public sealed record GetRolePermissionsQuery(string RoleId)
    : IQuery<Result<List<RolePermissionResponse>>>,
        ICacheable
{
    public string CacheKey => $"Roles:permissions:{RoleId}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}

/// <summary>
/// Get available permissions for the current user's tenant, grouped by Module â†’ Category.
/// Super admin receives full catalog; tenant admin receives tenant's permission pool.
/// Used by the Role Detail page — no client-side grouping needed.
/// </summary>
public sealed record GetCurrentTenantAvailablePermissionsGroupedQuery(string? Search = null)
    : IQuery<Result<List<PermissionModuleGroup>>>;

/// <summary>Get count of admins assigned to a role.</summary>
/// <summary>
/// Represents the GetRoleAdminCountQuery type.
/// </summary>
public sealed record GetRoleAdminCountQuery(string Id) : IQuery<Result<int>>;
