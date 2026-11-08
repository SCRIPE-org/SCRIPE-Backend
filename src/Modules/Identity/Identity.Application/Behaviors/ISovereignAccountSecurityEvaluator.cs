namespace Identity.Application.Behaviors;

/// <summary>
/// Evaluates B2B enterprise security policies (CIDR allowlist and 15-minute Biometric Sudo elevation)
/// for administrative account operations.
/// </summary>
public interface ISovereignAccountSecurityEvaluator
{
    /// <summary>
    /// Verifies whether the client IP address is permitted by the administrator's CIDR allowlist.
    /// </summary>
    Task<(bool Allowed, string? MatchedPolicyReason)> EvaluateIpAllowlistAsync(
        Guid adminId,
        string? clientIpAddress,
        CancellationToken ct = default
    );

    /// <summary>
    /// Grants a 15-minute Biometric / TOTP Sudo elevation window for the specified administrator.
    /// </summary>
    DateTime GrantSudoElevation(Guid adminId);

    /// <summary>
    /// Checks whether the administrator currently holds an active 15-minute Sudo elevation window.
    /// </summary>
    (bool IsActive, DateTime? ExpiresAtUtc) GetSudoElevationStatus(Guid adminId);
}
