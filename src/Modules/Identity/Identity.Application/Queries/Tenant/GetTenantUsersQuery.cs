using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get users for a specific tenant (paginated).</summary>
public sealed record GetTenantUsersQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<UserListResponse>>>;
