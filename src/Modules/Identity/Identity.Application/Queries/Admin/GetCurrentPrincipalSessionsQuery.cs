using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Query to get all active sessions for the current principal
/// </summary>
public sealed record GetCurrentPrincipalSessionsQuery(Guid AdminId, string? CurrentToken)
    : IQuery<Result<IReadOnlyList<ActiveSessionResponse>>>;
