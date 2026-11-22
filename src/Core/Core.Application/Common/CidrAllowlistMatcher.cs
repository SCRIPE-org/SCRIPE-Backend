using System.Net;
using System.Text.Json;

namespace Core.Application.Common;

/// <summary>
/// Shared CIDR allowlist parser and IP matcher used across admin security profiles,
/// personal access tokens, and global CIDR enforcement middleware.
/// Supports IPv4, IPv6, bare host IPs, optional <c>#label</c> comments, and IPv4-mapped IPv6 addresses.
/// </summary>
public static class CidrAllowlistMatcher
{
    /// <summary>Parses a JSON array of CIDR / IP entries; returns empty when missing or invalid.</summary>
    public static IReadOnlyList<string> ParseJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Returns true when the allowlist contains no active restrictions (null, empty, or wildcard).</summary>
    public static bool IsUnrestricted(IReadOnlyList<string>? cidrs)
    {
        if (cidrs is null || cidrs.Count == 0)
            return true;

        foreach (var raw in cidrs)
        {
            var clean = StripLabel(raw);
            if (
                string.Equals(clean, "0.0.0.0/0", StringComparison.Ordinal)
                || string.Equals(clean, "::/0", StringComparison.Ordinal)
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Validates that an entry is a well-formed IPv4/IPv6 address or CIDR block (optional <c>#label</c>).</summary>
    public static bool IsValidEntry(string? entry)
    {
        var clean = StripLabel(entry);
        if (string.IsNullOrWhiteSpace(clean))
            return false;

        return clean.Contains('/')
            ? IPNetwork.TryParse(clean, out _)
            : IPAddress.TryParse(clean, out _);
    }

    /// <summary>Tries to parse a client IP string, normalizing IPv4-mapped IPv6 addresses to IPv4.</summary>
    public static bool TryParseClientIp(string? rawIp, out IPAddress ipAddress)
    {
        ipAddress = IPAddress.None;
        if (string.IsNullOrWhiteSpace(rawIp))
            return false;

        if (!IPAddress.TryParse(rawIp.Trim(), out var parsed))
            return false;

        ipAddress = parsed.IsIPv4MappedToIPv6 ? parsed.MapToIPv4() : parsed;
        return true;
    }

    /// <summary>Returns true if <paramref name="clientIp"/> matches any entry in <paramref name="cidrs"/>.</summary>
    public static bool MatchesAny(IPAddress clientIp, IReadOnlyList<string> cidrs)
    {
        var normalized = clientIp.IsIPv4MappedToIPv6 ? clientIp.MapToIPv4() : clientIp;

        foreach (var raw in cidrs)
        {
            if (MatchesSingle(normalized, raw))
                return true;
        }

        return false;
    }

    /// <summary>Returns true if <paramref name="clientIp"/> matches a single IP or CIDR entry.</summary>
    public static bool MatchesSingle(IPAddress clientIp, string? entry)
    {
        var clean = StripLabel(entry);
        if (string.IsNullOrWhiteSpace(clean))
            return false;

        if (!clean.Contains('/'))
        {
            if (!IPAddress.TryParse(clean, out var singleIp))
                return false;

            var normalizedSingle = singleIp.IsIPv4MappedToIPv6 ? singleIp.MapToIPv4() : singleIp;
            return clientIp.Equals(normalizedSingle);
        }

        return IPNetwork.TryParse(clean, out var network) && network.Contains(clientIp);
    }

    private static string StripLabel(string? entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
            return string.Empty;

        var trimmed = entry.Trim();
        var hashIndex = trimmed.IndexOf('#');
        return hashIndex >= 0 ? trimmed[..hashIndex].Trim() : trimmed;
    }
}
