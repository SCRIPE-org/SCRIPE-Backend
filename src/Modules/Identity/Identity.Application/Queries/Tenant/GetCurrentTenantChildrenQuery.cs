using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get children of the current user's tenant (paginated).</summary>
public sealed record GetCurrentTenantChildrenQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<TenantTreeNode>>>;
