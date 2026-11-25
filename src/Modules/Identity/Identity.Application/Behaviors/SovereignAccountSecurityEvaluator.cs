using System.Net;
using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Behaviors;

/// <summary>
/// Default implementation of <see cref="ISovereignAccountSecurityEvaluator"/>.
/// </summary>
public sealed class SovereignAccountSecurityEvaluator : ISovereignAccountSecurityEvaluator
{
    private readonly ISovereignAccountRepository _repository;

    /// <summary>
    /// Initializes a new instance of <see cref="SovereignAccountSecurityEvaluator"/>.
    /// </summary>
    public SovereignAccountSecurityEvaluator(ISovereignAccountRepository repository)
    {
        _repository = repository;
    }

    /// <summary>
    /// Evaluates whether the client IP address satisfies the administrator's CIDR allowlist policy.
    /// </summary>
    public async Task<(bool Allowed, string? MatchedPolicyReason)> EvaluateIpAllowlistAsync(
        Guid adminId,
        string? clientIpAddress,
        CancellationToken ct = default
    )
    {
        var profile = await _repository.GetSecurityProfileReadOnlyAsync(adminId, ct);
        if (profile is null)
            return (true, null);

        var cidrs = CidrAllowlistMatcher.ParseJson(profile.AllowedCidrsJson);
        if (CidrAllowlistMatcher.IsUnrestricted(cidrs))
            return (true, null);

        if (!CidrAllowlistMatcher.TryParseClientIp(clientIpAddress, out var clientIp))
        {
            return (
                false,
                "Client IP address could not be determined for configured CIDR allowlist enforcement."
            );
        }

        if (CidrAllowlistMatcher.MatchesAny(clientIp, cidrs))
            return (true, null);

        return (
            false,
            $"Client IP '{clientIpAddress}' is not within the configured CIDR allowlist."
        );
    }

    /// <summary>
    /// Computes the lowercase hexadecimal SHA-256 hash of the supplied input string.
    /// </summary>
    public static string HashSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>
    /// Validates whether a CIDR or bare IP entry is syntactically well-formed.
    /// Supports optional friendly labels appended with '#'.
    /// </summary>
    public static bool IsValidCidrEntry(string? cidr) => CidrAllowlistMatcher.IsValidEntry(cidr);
}
