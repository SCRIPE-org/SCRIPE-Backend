using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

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

/// <summary>
/// Default implementation of <see cref="ISovereignAccountSecurityEvaluator"/>.
/// </summary>
public sealed class SovereignAccountSecurityEvaluator : ISovereignAccountSecurityEvaluator
{
    private readonly ISovereignAccountRepository _repository;
    private readonly IMemoryCache? _cache;

    public SovereignAccountSecurityEvaluator(
        ISovereignAccountRepository repository,
        IMemoryCache? cache = null
    )
    {
        _repository = repository;
        _cache = cache;
    }

    public async Task<(bool Allowed, string? MatchedPolicyReason)> EvaluateIpAllowlistAsync(
        Guid adminId,
        string? clientIpAddress,
        CancellationToken ct = default
    )
    {
        var profile = await _repository.GetSecurityProfileReadOnlyAsync(adminId, ct);
        if (profile is null)
            return (true, null);

        if (string.IsNullOrWhiteSpace(profile.AllowedCidrsJson) || string.IsNullOrWhiteSpace(clientIpAddress))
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

        if (cidrs is null || cidrs.Count == 0 || cidrs.Contains("0.0.0.0/0") || cidrs.Contains("::/0"))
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

        return (false, $"Client IP '{clientIpAddress}' is not within the configured CIDR allowlist.");
    }

    public DateTime GrantSudoElevation(Guid adminId)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(15);
        _cache?.Set($"sovereign:sudo:{adminId}", expiresAt, TimeSpan.FromMinutes(15));
        return expiresAt;
    }

    public (bool IsActive, DateTime? ExpiresAtUtc) GetSudoElevationStatus(Guid adminId)
    {
        if (_cache is not null && _cache.TryGetValue<DateTime>($"sovereign:sudo:{adminId}", out var expiresAt))
        {
            if (expiresAt > DateTime.UtcNow)
                return (true, expiresAt);
        }

        return (false, null);
    }

    public static string HashSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool IsIpInCidr(IPAddress ip, string cidr)
    {
        if (string.IsNullOrWhiteSpace(cidr))
            return false;

        var parts = cidr.Trim().Split('/');
        if (!IPAddress.TryParse(parts[0], out var networkIp))
            return false;

        if (parts.Length == 1)
            return ip.Equals(networkIp);

        if (!int.TryParse(parts[1], out var prefixLength))
            return false;

        var ipBytes = ip.GetAddressBytes();
        var networkBytes = networkIp.GetAddressBytes();
        if (ipBytes.Length != networkBytes.Length)
            return false;

        var fullBytes = prefixLength / 8;
        var remainingBits = prefixLength % 8;

        for (var i = 0; i < fullBytes && i < ipBytes.Length; i++)
        {
            if (ipBytes[i] != networkBytes[i])
                return false;
        }

        if (remainingBits > 0 && fullBytes < ipBytes.Length)
        {
            var mask = (byte)(0xFF << (8 - remainingBits));
            if ((ipBytes[fullBytes] & mask) != (networkBytes[fullBytes] & mask))
                return false;
        }

        return true;
    }
}
