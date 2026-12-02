using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get paginated list of tenants.</summary>
public sealed record GetTenantsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? ParentTenantId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<TenantListResponse>>>;
