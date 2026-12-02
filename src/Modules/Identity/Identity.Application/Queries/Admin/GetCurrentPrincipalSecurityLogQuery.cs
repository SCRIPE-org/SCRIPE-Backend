using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Query to get security activity log for the current principal.
/// Returns recent security-relevant events (login, password change, 2FA, session revocation).
/// </summary>
public sealed record GetCurrentPrincipalSecurityLogQuery(
    Guid AdminId,
    int PageSize = 50,
    int Page = 1
) : IQuery<Result<IReadOnlyList<SecurityLogEntry>>>;
