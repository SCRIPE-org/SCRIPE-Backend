using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// Get current authenticated principal's profile
/// </summary>
public sealed record GetCurrentPrincipalQuery() : IQuery<Result<UserResponse>>;
