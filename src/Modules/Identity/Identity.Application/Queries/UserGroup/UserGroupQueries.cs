using Core.Application.Common;
using AstraFlow.Mediator;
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
) : IRequest<Result<PagedResult<UserGroupListItemResponse>>>;

/// <summary>
/// Get user groups for current user's tenant
/// </summary>
public sealed record GetMyTenantUserGroupsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IRequest<Result<PagedResult<UserGroupListItemResponse>>>;

/// <summary>
/// Get user group by ID with all details (members, roles, restrictions)
/// </summary>
public sealed record GetUserGroupByIdQuery(string Id) : IRequest<Result<UserGroupDetailResponse>>;

/// <summary>
/// Get user groups by tenant ID (lightweight, for tenant detail tab)
/// </summary>
public sealed record GetUserGroupsByTenantQuery(string TenantId)
    : IRequest<Result<IReadOnlyList<UserGroupListItemResponse>>>;
