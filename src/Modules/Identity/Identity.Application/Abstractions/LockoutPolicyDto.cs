namespace Identity.Application.Abstractions;

/// <summary>
/// Effective account lockout thresholds reconciled across tenant configuration, entitlements, and platform defaults.
/// </summary>
/// <param name="MaxAttempts">Maximum consecutive failed login attempts before lockout.</param>
/// <param name="LockoutMinutes">Lockout duration in minutes once <paramref name="MaxAttempts"/> is reached.</param>
public sealed record LockoutPolicyDto(int MaxAttempts, int LockoutMinutes);
