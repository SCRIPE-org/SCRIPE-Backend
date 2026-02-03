using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Get tenants query with pagination
/// </summary>
public sealed record GetTenantsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? ParentTenantId = null
) : IQuery<PagedResult<TenantListResponse>>;

/// <summary>
/// Get tenant by ID query
/// </summary>
public sealed record GetTenantByIdQuery(string Id) : IQuery<TenantResponse>;

/// <summary>
/// Get tenant hierarchy tree query
/// </summary>
public sealed record GetTenantHierarchyQuery(string? RootTenantId = null)
    : IQuery<List<TenantTreeNode>>;

/// <summary>
/// Get admins for a specific tenant (drill-down)
/// Requires: tenants.view_admins permission
/// </summary>
public sealed record GetTenantAdminsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<AdminListResponse>>;

/// <summary>
/// Get roles for a specific tenant (drill-down)
/// Requires: tenants.view_roles permission
/// </summary>
public sealed record GetTenantRolesQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<RoleListResponse>>;

/// <summary>
/// Get statistics for a specific tenant (dashboard)
/// Requires: tenants.view permission
/// </summary>
public sealed record GetTenantStatsQuery(string TenantId) : IQuery<TenantStatsResponse>;
