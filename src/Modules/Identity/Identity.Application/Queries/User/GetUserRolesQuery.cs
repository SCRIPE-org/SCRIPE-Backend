using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// Get admin's assigned roles
/// </summary>
public sealed record GetUserRolesQuery(string AdminId) : IQuery<Result<List<UserRoleResponse>>>;
