using Core.Application.Common;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get roles for a specific tenant (paginated).</summary>
public sealed record GetTenantRolesQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<RoleListResponse>>>;
