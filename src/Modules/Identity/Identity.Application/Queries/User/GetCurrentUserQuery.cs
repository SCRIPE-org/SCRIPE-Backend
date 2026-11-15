using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// Query to get current user (for authenticated users)
/// </summary>
public sealed record GetCurrentUserQuery() : IQuery<Result<UserResponse>>;
