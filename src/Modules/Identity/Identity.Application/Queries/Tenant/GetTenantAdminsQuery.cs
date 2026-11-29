using Core.Application.Common;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get admins for a specific tenant (paginated).</summary>
public sealed record GetTenantAdminsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<AdminListResponse>>>;
