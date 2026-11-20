using Core.Application.Common;
using Identity.Application.DTOs.UserGroup;

namespace Identity.Application.Queries.UserGroup;

/// <summary>
/// Get paginated list of user groups (filterable)
/// </summary>
public sealed record GetUserGroupsQuery(
    int Page = 1,
    int PageSize = 20,
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<UserGroupListItemResponse>>>;
