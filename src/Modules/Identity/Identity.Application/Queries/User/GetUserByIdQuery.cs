using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// Query to get user by ID
/// </summary>
public sealed record GetUserByIdQuery(string Id) : IQuery<Result<UserResponse>>;
