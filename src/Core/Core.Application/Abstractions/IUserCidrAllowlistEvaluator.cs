namespace Core.Application.Abstractions;

/// <summary>
/// Global runtime evaluator for an operator's <c>UserSecurityProfile.AllowedCidrsJson</c> policy.
/// Invoked by post-authentication HTTP middleware across every backend module, with short-lived caching
/// invalidated immediately when the allowlist is updated.
/// </summary>
public interface IUserCidrAllowlistEvaluator
{
    /// <summary>
    /// Checks whether <paramref name="clientIpAddress"/> is allowed for <paramref name="userId"/>.
    /// </summary>
    Task<(bool Allowed, string? Reason)> EvaluateAsync(
        Guid userId,
        string? clientIpAddress,
        CancellationToken ct = default
    );

    /// <summary>Evicts cached CIDR entries for an operator after a security profile update.</summary>
    void Invalidate(Guid userId);
}
