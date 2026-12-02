using Core.Application.Common;
using Identity.Application.DTOs.UserGroup;

namespace Identity.Application.Queries.UserGroup;

/// <summary>
/// Get user groups for current user's tenant
/// </summary>
public sealed record GetCurrentTenantUserGroupsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<UserGroupListItemResponse>>>;
