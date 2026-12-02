namespace Core.Application.Abstractions;

/// <summary>
/// Global runtime evaluator for an administrator's <c>AdminSecurityProfile.AllowedCidrsJson</c> policy.
/// Invoked by post-authentication HTTP middleware across every backend module, with short-lived caching
/// invalidated immediately when the allowlist is updated.
/// </summary>
public interface IAdminCidrAllowlistEvaluator
{
    /// <summary>
    /// Checks whether <paramref name="clientIpAddress"/> is allowed for <paramref name="adminId"/>.
    /// </summary>
    Task<(bool Allowed, string? Reason)> EvaluateAsync(
        Guid adminId,
        string? clientIpAddress,
        CancellationToken ct = default
    );

    /// <summary>Evicts cached CIDR entries for an administrator after a security profile update.</summary>
    void Invalidate(Guid adminId);
}
