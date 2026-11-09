using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// Query to get paginated list of users
/// </summary>
public sealed record GetUsersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<UserListResponse>>>;

/// <summary>
/// Query to get user by ID
/// </summary>
public sealed record GetUserByIdQuery(string Id) : IQuery<Result<UserResponse>>;

/// <summary>
/// Query to get current user (for authenticated users)
/// </summary>
public sealed record GetCurrentUserQuery() : IQuery<Result<UserResponse>>;
