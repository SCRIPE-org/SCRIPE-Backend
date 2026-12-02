using Core.Application.Common;
using Identity.Application.DTOs.UserGroup;

namespace Identity.Application.Queries.UserGroup;

/// <summary>
/// Get user groups by tenant ID (lightweight, for tenant detail tab)
/// </summary>
public sealed record GetUserGroupsByTenantQuery(string TenantId)
    : IQuery<Result<IReadOnlyList<UserGroupListItemResponse>>>;
