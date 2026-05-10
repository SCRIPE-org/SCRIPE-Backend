using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// Query to get paginated list of users
/// </summary>
public record GetUsersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<PagedResult<UserListResponse>>;

/// <summary>
/// Query to get user by ID
/// </summary>
public record GetUserByIdQuery(string Id) : IQuery<UserResponse>;

/// <summary>
/// Query to get current user (for authenticated users)
/// </summary>
public record GetCurrentUserQuery() : IQuery<UserResponse>;
