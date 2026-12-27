using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// Get users belonging to the current user's tenant
/// If current user is system user (no tenant), returns error
/// </summary>
public sealed record GetCurrentTenantUsersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<UserListResponse>>>;
