using System.Globalization;
using Microsoft.Extensions.Hosting;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Strict RFC-compliant URI, single-label DNS wildcard, and Referer authority parsing helpers
/// for <see cref="Fido2PasskeyService"/>.
/// </summary>
public sealed partial class Fido2PasskeyService
{
    private static bool TryMatchWildcardOrigin(
        string candidateScheme,
        string candidateHost,
        int candidatePort,
        string pattern,
        bool allowHttpLocalhost
    )
    {
        if (
            !TryParseWildcardPattern(
                pattern,
                allowHttpLocalhost,
                out _,
                out var patternScheme,
                out var baseHost,
                out var patternPort
            )
        )
        {
            return false;
        }

        if (!string.Equals(candidateScheme, patternScheme, StringComparison.Ordinal))
            return false;

        if (candidatePort != patternPort)
            return false;

        var dotBaseHost = "." + baseHost;
        if (
            candidateHost.Length <= dotBaseHost.Length
            || !candidateHost.EndsWith(dotBaseHost, StringComparison.Ordinal)
        )
            return false;

        // Single DNS label only: reject empty, multi-label (contains '.'), or non-RFC-1123 prefixes.
        var singleLabel = candidateHost[..^dotBaseHost.Length];
        return !singleLabel.Contains('.', StringComparison.Ordinal) && IsValidDnsLabel(singleLabel);
    }

    private static bool TryParseWildcardPattern(
        string pattern,
        bool allowHttpLocalhost,
        out string normalizedPattern,
        out string scheme,
        out string baseHost,
        out int port
    )
    {
        normalizedPattern = string.Empty;
        scheme = string.Empty;
        baseHost = string.Empty;
        port = 0;

        if (string.IsNullOrWhiteSpace(pattern))
            return false;

        var trimmed = pattern.Trim();
        if (
            HasUnsafeOriginCharacters(trimmed, allowWildcard: true)
            || trimmed.IndexOf('*') != trimmed.LastIndexOf('*')
        )
            return false;

        var schemeIdx = trimmed.IndexOf("://", StringComparison.Ordinal);
        if (schemeIdx <= 0)
            return false;

        scheme = trimmed[..schemeIdx].ToLowerInvariant();
        if (scheme != Uri.UriSchemeHttps && scheme != Uri.UriSchemeHttp)
            return false;

        var authority = trimmed[(schemeIdx + 3)..];
        if (authority.EndsWith('/'))
            authority = authority[..^1];

        if (
            authority.Contains('/', StringComparison.Ordinal)
            || !authority.StartsWith("*.", StringComparison.Ordinal)
        )
            return false;

        var hostAndPort = authority[2..];
        var colonIdx = hostAndPort.IndexOf(':');
        if (colonIdx >= 0)
        {
            if (hostAndPort.LastIndexOf(':') != colonIdx)
                return false;

            var portPart = hostAndPort[(colonIdx + 1)..];
            if (
                string.IsNullOrEmpty(portPart)
                || !int.TryParse(
                    portPart,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out port
                )
                || port < 1
                || port > 65535
            )
                return false;

            baseHost = hostAndPort[..colonIdx].ToLowerInvariant();
        }
        else
        {
            baseHost = hostAndPort.ToLowerInvariant();
            port = scheme == Uri.UriSchemeHttps ? 443 : 80;
        }

        if (!IsValidHostName(baseHost))
            return false;

        if (
            !string.Equals(baseHost, "localhost", StringComparison.Ordinal)
            && !baseHost.Contains('.', StringComparison.Ordinal)
        )
            return false;

        if (
            scheme == Uri.UriSchemeHttp
            && (
                !allowHttpLocalhost
                || !string.Equals(baseHost, "localhost", StringComparison.Ordinal)
            )
        )
            return false;

        var defaultPort = scheme == Uri.UriSchemeHttps ? 443 : 80;
        normalizedPattern =
            port == defaultPort ? $"{scheme}://*.{baseHost}" : $"{scheme}://*.{baseHost}:{port}";
        return true;
    }

    private static bool TryParseStrictOrigin(
        string? raw,
        bool allowHttpLocalhost,
        bool rejectTrailingSlash,
        out string normalized,
        out string scheme,
        out string host,
        out int port
    )
    {
        normalized = string.Empty;
        scheme = string.Empty;
        host = string.Empty;
        port = 0;

        if (string.IsNullOrWhiteSpace(raw) || HasUnsafeOriginCharacters(raw, allowWildcard: false))
            return false;

        var candidate = rejectTrailingSlash ? raw : raw.TrimEnd('/');
        if (rejectTrailingSlash && candidate.EndsWith('/'))
            return false;

        var schemeIdx = candidate.IndexOf("://", StringComparison.Ordinal);
        if (schemeIdx <= 0)
            return false;

        var authority = candidate[(schemeIdx + 3)..];
        var authorityEnd = authority.IndexOf('/');
        if (authorityEnd >= 0)
        {
            if (rejectTrailingSlash || authorityEnd != authority.Length - 1)
                return false;
            authority = authority[..authorityEnd];
        }

        if (authority.EndsWith(':') || !Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
            return false;

        if (
            !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
        )
            return false;

        if (!string.Equals(uri.AbsolutePath, "/", StringComparison.Ordinal))
            return false;

        scheme = uri.Scheme.ToLowerInvariant();
        if (scheme != Uri.UriSchemeHttps && scheme != Uri.UriSchemeHttp)
            return false;

        host = uri.Host.ToLowerInvariant();
        if (!IsLoopbackHost(host) && !IsValidHostName(host))
            return false;

        if (
            scheme == Uri.UriSchemeHttp
            && (!allowHttpLocalhost || !IsPermittedHttpLocalhostHost(host))
        )
            return false;

        port = uri.Port;
        normalized = uri.IsDefaultPort ? $"{scheme}://{host}" : $"{scheme}://{host}:{port}";
        return true;
    }

    private static bool TryExtractOriginFromReferer(string referer, out string origin)
    {
        origin = string.Empty;
        if (
            string.IsNullOrWhiteSpace(referer)
            || referer.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))
            || referer.Contains('@', StringComparison.Ordinal)
        )
            return false;

        if (
            !Uri.TryCreate(referer, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
        )
            return false;

        var scheme = uri.Scheme.ToLowerInvariant();
        if (scheme != Uri.UriSchemeHttps && scheme != Uri.UriSchemeHttp)
            return false;

        var host = uri.Host.ToLowerInvariant();
        origin = uri.IsDefaultPort ? $"{scheme}://{host}" : $"{scheme}://{host}:{uri.Port}";
        return true;
    }

    private static bool HasUnsafeOriginCharacters(string raw, bool allowWildcard) =>
        raw.Any(ch =>
            char.IsControl(ch)
            || char.IsWhiteSpace(ch)
            || ch is '@' or '?' or '#' or '\\'
            || (!allowWildcard && ch == '*')
        );

    private static bool IsLoopbackHost(string host) =>
        host is "localhost" or "127.0.0.1" or "[::1]" or "::1";

    private static bool IsPermittedHttpLocalhostHost(string host)
    {
        if (IsLoopbackHost(host))
            return true;

        const string localhostSuffix = ".localhost";
        if (
            !host.EndsWith(localhostSuffix, StringComparison.Ordinal)
            || host.Length <= localhostSuffix.Length
        )
            return false;

        var label = host[..^localhostSuffix.Length];
        return !label.Contains('.', StringComparison.Ordinal) && IsValidDnsLabel(label);
    }

    private static bool IsValidHostName(string host) =>
        !string.IsNullOrEmpty(host)
        && host.Length <= 253
        && !host.StartsWith('.')
        && !host.EndsWith('.')
        && host.Split('.').All(IsValidDnsLabel);

    private static bool IsValidDnsLabel(string label)
    {
        if (string.IsNullOrEmpty(label) || label.Length > 63)
            return false;

        for (var i = 0; i < label.Length; i++)
        {
            var c = label[i];
            var isAlnum = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
            if ((i == 0 || i == label.Length - 1) ? !isAlnum : (!isAlnum && c != '-'))
                return false;
        }

        return true;
    }

    private static bool IsDevelopmentEnvironment()
    {
        var env =
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        return string.Equals(env, Environments.Development, StringComparison.OrdinalIgnoreCase);
    }
}
