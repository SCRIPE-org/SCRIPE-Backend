namespace Identity.Application.Abstractions;

/// <summary>
/// Effective authentication session and token lifetime policy reconciled across entitlements and JWT/security options.
/// </summary>
/// <param name="AccessTokenExpiryMinutes">Access JWT lifetime in minutes.</param>
/// <param name="RefreshTokenExpiryDays">Refresh token lifetime in days.</param>
/// <param name="SessionTimeoutMinutes">Effective interactive session timeout ceiling in minutes.</param>
/// <param name="MaxConcurrentSessions">Maximum active sessions allowed, or null when unlimited.</param>
public sealed record SessionPolicyDto(
    int AccessTokenExpiryMinutes,
    int RefreshTokenExpiryDays,
    int SessionTimeoutMinutes,
    int? MaxConcurrentSessions
);
