using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Behaviors;

/// <summary>
/// Default implementation of <see cref="ISovereignAccountSecurityEvaluator"/>.
/// </summary>
public sealed class SovereignAccountSecurityEvaluator : ISovereignAccountSecurityEvaluator
{
    private readonly ISovereignAccountRepository _repository;
    private readonly IMemoryCache? _cache;

    /// <summary>
    /// Initializes a new instance of <see cref="SovereignAccountSecurityEvaluator"/>.
    /// </summary>
    public SovereignAccountSecurityEvaluator(
        ISovereignAccountRepository repository,
        IMemoryCache? cache = null
    )
    {
        _repository = repository;
        _cache = cache;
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

        if (
            string.IsNullOrWhiteSpace(profile.AllowedCidrsJson)
            || string.IsNullOrWhiteSpace(clientIpAddress)
        )
            return (true, null);

        List<string>? cidrs;
        try
        {
            cidrs = JsonSerializer.Deserialize<List<string>>(profile.AllowedCidrsJson);
        }
        catch (JsonException)
        {
            return (true, null);
        }

        if (
            cidrs is null
            || cidrs.Count == 0
            || cidrs.Contains("0.0.0.0/0")
            || cidrs.Contains("::/0")
        )
            return (true, null);

        if (!IPAddress.TryParse(clientIpAddress, out var clientIp))
            return (true, null);

        if (IPAddress.IsLoopback(clientIp))
            return (true, null);

        foreach (var cidr in cidrs)
        {
            if (IsIpInCidr(clientIp, cidr))
                return (true, null);
        }

        return (
            false,
            $"Client IP '{clientIpAddress}' is not within the configured CIDR allowlist."
        );
    }

    /// <summary>
    /// Grants a 15-minute Sudo elevation window for the specified administrator.
    /// </summary>
    public DateTime GrantSudoElevation(Guid adminId)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(15);
        _cache?.Set($"sovereign:sudo:{adminId}", expiresAt, TimeSpan.FromMinutes(15));
        return expiresAt;
    }

    /// <summary>
    /// Gets the current Sudo elevation status and UTC expiration timestamp for the specified administrator.
    /// </summary>
    public (bool IsActive, DateTime? ExpiresAtUtc) GetSudoElevationStatus(Guid adminId)
    {
        if (
            _cache is not null
            && _cache.TryGetValue<DateTime>($"sovereign:sudo:{adminId}", out var expiresAt)
        )
        {
            if (expiresAt > DateTime.UtcNow)
                return (true, expiresAt);
        }

        return (false, null);
    }

    /// <summary>
    /// Computes the lowercase hexadecimal SHA-256 hash of the supplied input string.
    /// </summary>
    public static string HashSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool IsIpInCidr(IPAddress ip, string cidr)
    {
        if (string.IsNullOrWhiteSpace(cidr))
            return false;

        // Strip friendly label if present (e.g. "10.0.0.0/24#Office" -> "10.0.0.0/24")
        var cleanCidr = cidr.Trim();
        var hashIndex = cleanCidr.IndexOf('#');
        if (hashIndex >= 0)
        {
            cleanCidr = cleanCidr[..hashIndex].Trim();
        }

        if (string.IsNullOrWhiteSpace(cleanCidr))
            return false;

        // Auto-append /32 or /128 if bare IP
        if (!cleanCidr.Contains('/'))
        {
            if (IPAddress.TryParse(cleanCidr, out var singleIp))
            {
                return ip.Equals(singleIp);
            }
            return false;
        }

        if (IPNetwork.TryParse(cleanCidr, out var network))
        {
            return network.Contains(ip);
        }

        return false;
    }
}
