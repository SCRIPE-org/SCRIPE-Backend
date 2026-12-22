using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// Get admin by ID query
/// </summary>
public sealed record GetUserByIdQuery(string EncryptedId) : IQuery<Result<UserResponse>>;
