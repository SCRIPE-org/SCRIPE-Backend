namespace Identity.Application.Services;

/// <summary>
/// Shared strict origin parser, canonical central origin classifier, and <c>PlatformDomain</c>
/// workspace subdomain matcher reused across <c>Identity.Application</c> and <c>Identity.Infrastructure</c>.
/// </summary>
public static partial class AuthOriginValidation
{
    private const string DefaultAdminDomain = "admin.scripe.org";
    private const string DefaultInternalAdminDomain = "scripe.admin.scripe.org";

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="host"/> is an accepted loopback host.
    /// </summary>
    public static bool IsLoopbackHost(string? host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
        || string.Equals(host, "127.0.0.1", StringComparison.Ordinal)
        || string.Equals(host, "::1", StringComparison.Ordinal)
        || string.Equals(host, "[::1]", StringComparison.Ordinal);

    /// <summary>
    /// Parses <paramref name="rawOrigin"/> strictly as an <c>http(s)</c> origin with no UserInfo,
    /// path, query, fragment, trailing slash (unless <paramref name="allowTrailingSlash"/> is
    /// enabled for configured base URLs), internal whitespace, or non-loopback HTTP.
    /// </summary>
    public static bool TryParseStrictOrigin(
        string? rawOrigin,
        out Uri? originUri,
        out string canonicalOrigin,
        bool allowTrailingSlash = false
    )
    {
        originUri = null;
        canonicalOrigin = string.Empty;

        if (string.IsNullOrWhiteSpace(rawOrigin))
            return false;

        var candidate = rawOrigin.Trim();
        if (
            candidate.IndexOfAny(['@', '?', '#', '\\']) >= 0
            || candidate.Any(char.IsWhiteSpace)
            || candidate.Any(char.IsControl)
        )
        {
            return false;
        }

        if (allowTrailingSlash)
        {
            candidate = candidate.TrimEnd('/');
        }
        else if (candidate.EndsWith('/'))
        {
            return false;
        }

        if (
            !Uri.TryCreate(candidate, UriKind.Absolute, out var parsed)
            || string.IsNullOrEmpty(parsed.Host)
            || parsed.Host.EndsWith('.')
            || parsed.Host.Contains("..", StringComparison.Ordinal)
            || !string.IsNullOrEmpty(parsed.UserInfo)
            || !string.IsNullOrEmpty(parsed.Query)
            || !string.IsNullOrEmpty(parsed.Fragment)
            || !string.Equals(parsed.AbsolutePath, "/", StringComparison.Ordinal)
            || !string.Equals(parsed.PathAndQuery, "/", StringComparison.Ordinal)
            || parsed.Port is < 1 or > 65535
        )
        {
            return false;
        }

        var scheme = parsed.Scheme.ToLowerInvariant();
        if (scheme != Uri.UriSchemeHttps)
        {
            if (scheme != Uri.UriSchemeHttp || !IsLoopbackHost(parsed.Host))
                return false;
        }

        if (parsed.HostNameType == UriHostNameType.Dns && !IsValidDnsName(parsed.Host))
            return false;

        var normalizedHost =
            parsed.HostNameType == UriHostNameType.IPv6
                ? parsed.Host
                : parsed.Host.ToLowerInvariant();

        canonicalOrigin = parsed.IsDefaultPort
            ? $"{scheme}://{normalizedHost}"
            : $"{scheme}://{normalizedHost}:{parsed.Port}";
        originUri = parsed;
        return true;
    }

    private static bool IsValidDnsName(string host)
    {
        if (host.Length is 0 or > 253)
            return false;

        foreach (var label in host.Split('.'))
        {
            if (!IsValidDnsLabel(label))
                return false;
        }

        return true;
    }

    private static bool IsValidDnsLabel(string label)
    {
        if (label.Length is 0 or > 63)
            return false;

        if (!IsAsciiAlphaNumeric(label[0]) || !IsAsciiAlphaNumeric(label[^1]))
            return false;

        for (var i = 1; i < label.Length - 1; i++)
        {
            var c = label[i];
            if (!IsAsciiAlphaNumeric(c) && c != '-')
                return false;
        }

        return true;
    }

    private static bool IsAsciiAlphaNumeric(char c) =>
        (c is >= 'a' and <= 'z') || (c is >= 'A' and <= 'Z') || (c is >= '0' and <= '9');
}
