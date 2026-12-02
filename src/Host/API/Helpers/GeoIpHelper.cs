using Core.Application.Abstractions;

namespace API.Helpers;

/// <summary>
/// Extracts the visitor's country code from request headers.
///
/// Detection precedence (first wins):
///   0. debugCountry          — ?debugCountry=EG / X-Debug-Country  (only if GeoIp:AllowDebugCountryOverride)
///   1. CF-IPCountry          — Cloudflare edge header              (only if origin verification succeeded)
///   2. X-Country-Code        — trusted reverse-proxy header        (only if verified AND GeoIp:TrustProxyHeaders)
///
/// 🔒 CF / proxy headers are trusted ONLY when the request passed Cloudflare origin
/// verification (see <c>CloudflareOriginVerificationMiddleware</c>). A request that did not
/// transit Cloudflare cannot spoof its country via these headers. When header detection
/// returns null, the caller falls back to <see cref="IGeoLocationService"/> (IP-geo on the
/// connection IP), then to USD.
///
/// This is a UX hint only — the billing currency is always re-derived + validated
/// server-side at checkout, so a wrong/spoofed result can never change what is charged.
/// </summary>
public static class GeoIpHelper
{
    /// <summary>
    /// Header-based country detection. <paramref name="originVerified"/> MUST be true for
    /// CF/proxy headers to be honored (pass <c>HttpContext.IsCloudflareOriginVerified()</c>).
    /// </summary>
    public static string? DetectCountryFromHeaders(
        HttpRequest request,
        GeoIpOptions options,
        bool originVerified
    )
    {
        // 0. Debug override — local dev / QA only; highest priority so QA can force a country.
        if (options.AllowDebugCountryOverride)
        {
            var debugCountry =
                request.Query["debugCountry"].FirstOrDefault()
                ?? request.Headers["X-Debug-Country"].FirstOrDefault();
            if (IsValidCountry(debugCountry))
                return debugCountry!.ToUpperInvariant();
        }

        // CF / proxy headers are spoofable unless the request provably came through Cloudflare.
        if (!originVerified)
            return null;

        // 1. Cloudflare edge header (CF strips any client-supplied value at the edge).
        var cfCountry = request.Headers["CF-IPCountry"].FirstOrDefault();
        if (IsValidCountry(cfCountry))
            return cfCountry!.ToUpperInvariant();

        // 2. Trusted reverse-proxy header.
        if (options.TrustProxyHeaders)
        {
            var proxyCountry = request.Headers["X-Country-Code"].FirstOrDefault();
            if (IsValidCountry(proxyCountry))
                return proxyCountry!.ToUpperInvariant();
        }

        return null;
    }

    /// <summary>
    /// Client IP for the IP-geo fallback. The ForwardedHeaders middleware has already
    /// resolved X-Forwarded-For into RemoteIpAddress, so we return that directly.
    /// </summary>
    public static string? GetClientIp(HttpRequest request) =>
        request.HttpContext.Connection.RemoteIpAddress?.ToString();

    private static bool IsValidCountry(string? code) =>
        !string.IsNullOrWhiteSpace(code)
        && code.Length == 2
        && code != "XX" // Cloudflare "unknown"
        && code != "T1"; // Cloudflare "Tor"
}
