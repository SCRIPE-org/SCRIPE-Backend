namespace Identity.Application.Behaviors;

/// <summary>
/// Evaluates B2B enterprise IP CIDR allowlist policy for operational account operations.
/// Sudo step-up elevation is handled exclusively by the session-bound cryptographic <see cref="Abstractions.ISudoService"/>.
/// </summary>
public interface ISovereignAccountSecurityEvaluator
{
    /// <summary>
    /// Verifies whether the client IP address is permitted by the operator's CIDR allowlist.
    /// </summary>
    Task<(bool Allowed, string? MatchedPolicyReason)> EvaluateIpAllowlistAsync(
        Guid userId,
        string? clientIpAddress,
        CancellationToken ct = default
    );
}
