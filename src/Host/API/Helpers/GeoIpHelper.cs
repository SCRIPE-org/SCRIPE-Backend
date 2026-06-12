namespace API.Helpers;

/// <summary>
/// Extracts the visitor's country code from the incoming HTTP request.
///
/// Detection chain (first wins):
///   1. CF-IPCountry      — Cloudflare header (free, injected at edge, not spoofable)
///   2. X-Country-Code    — custom header set by a trusted reverse-proxy / load balancer
///   3. X-Forwarded-For   — first IP in the chain (may be spoofed — UX only, not security)
///   4. RemoteIpAddress   — direct connection (development / no proxy)
///
/// Returns null if no country can be determined.
/// This is used ONLY for the signup plan-picker currency hint — it has no
/// security implications. The backend validates currency on checkout regardless.
/// </summary>
public static class GeoIpHelper
{
    /// <summary>
    /// Attempts to detect the ISO 3166-1 alpha-2 country code from the request.
    /// </summary>
    public static string? DetectCountry(HttpRequest request)
    {
        // 1. Cloudflare free header (most reliable behind CF)
        var cfCountry = request.Headers["CF-IPCountry"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(cfCountry) && cfCountry != "XX" && cfCountry != "T1")
            return cfCountry.ToUpperInvariant();

        // 2. Custom proxy header (trusted internal header)
        var proxyCountry = request.Headers["X-Country-Code"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(proxyCountry))
            return proxyCountry.ToUpperInvariant();

        // 3. X-Forwarded-For — first (leftmost) IP — may be spoofed
        // We deliberately do NOT do a DB geo-IP lookup here (no library dependency).
        // This path returns null; the caller defaults to USD.
        return null;
    }
}
