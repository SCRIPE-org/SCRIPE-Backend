using Core.Application.Common;
using Identity.Application.DTOs.UserGroup;

namespace Identity.Application.Queries.UserGroup;

/// <summary>
/// Get user group by ID with all details (members, roles, restrictions)
/// </summary>
public sealed record GetUserGroupByIdQuery(string Id) : IQuery<Result<UserGroupDetailResponse>>;
