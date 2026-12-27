using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// Get user's assigned roles
/// </summary>
public sealed record GetUserRolesQuery(string UserId) : IQuery<Result<List<UserRoleResponse>>>;
