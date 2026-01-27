using Core.Application.Common;
using Core.Application.Messaging;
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
