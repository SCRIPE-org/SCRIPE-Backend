namespace Core.Application.Abstractions;

/// <summary>
/// Configuration for visitor country detection used by the signup plan-picker
/// currency localization. Bound from the "GeoIp" section of appsettings.
///
/// Detection precedence (first non-null wins):
///   1. CF-IPCountry           — Cloudflare edge header (NOT spoofable; always trusted)
///   2. Trusted proxy headers  — X-Country-Code / X-Forwarded-For (only if TrustProxyHeaders)
///   3. Debug override         — ?debugCountry=EG / X-Debug-Country (only if AllowDebugCountryOverride)
///   4. IP-geolocation API     — free no-key lookup on the client IP (only if EnableIpApiFallback)
///   5. null                   — caller defaults to USD
/// </summary>
public sealed class GeoIpOptions
{
    public const string SectionName = "GeoIp";

    /// <summary>
    /// When true, fall back to a free IP-geolocation HTTP API if no header resolved
    /// the country. Recommended ON for any host not behind Cloudflare.
    /// </summary>
    public bool EnableIpApiFallback { get; set; } = true;

    /// <summary>
    /// Base URL of the free, no-key IP-geo provider. Must accept GET {url}/{ip} and
    /// return JSON with a "country_code" field (ipwho.is shape). Default: https://ipwho.is.
    /// </summary>
    public string IpApiProviderUrl { get; set; } = "https://ipwho.is";

    /// <summary>Hours to cache a successful per-IP lookup (IP→country rarely changes).</summary>
    public int CacheHours { get; set; } = 12;

    /// <summary>Seconds before the outbound IP-geo HTTP call is abandoned.</summary>
    public int RequestTimeoutSeconds { get; set; } = 5;

    /// <summary>
    /// Trust X-Country-Code / X-Forwarded-For headers. ONLY enable behind a trusted
    /// reverse proxy that overwrites these (never directly internet-facing) — these
    /// headers are client-spoofable otherwise. Cloudflare's CF-IPCountry is always trusted.
    /// </summary>
    public bool TrustProxyHeaders { get; set; } = false;

    /// <summary>
    /// Honor a manual country override via ?debugCountry=XX or the X-Debug-Country header.
    /// For local development / QA only — MUST be false in production.
    /// </summary>
    public bool AllowDebugCountryOverride { get; set; } = false;

    // ── Cloudflare origin verification ───────────────────────────────────────
    // Proves a request actually transited Cloudflare (Client → Cloudflare → api.scripe.org
    // → Render). Cloudflare injects a secret header at the edge (request-header Transform
    // Rule); the origin rejects any non-health request without it in production. ONLY after
    // this passes do we trust CF-IPCountry / CF-Connecting-IP / X-Forwarded-For.

    /// <summary>
    /// Require the Cloudflare origin-verification header on every non-health request.
    /// MUST be true in production (fail-closed). False in local development.
    /// </summary>
    public bool RequireCloudflareOriginVerification { get; set; } = false;

    /// <summary>
    /// Name of the secret header Cloudflare injects at the edge (Transform Rule).
    /// Default: "X-Scripe-Origin-Verify".
    /// </summary>
    public string OriginVerificationHeaderName { get; set; } = "X-Scripe-Origin-Verify";

    /// <summary>
    /// Shared secret expected in the origin-verification header. MUST come from an
    /// environment variable / secret store (GeoIp__OriginVerificationSecret) — never
    /// committed. Empty while RequireCloudflareOriginVerification=true fails closed at startup.
    /// Never logged.
    /// </summary>
    public string OriginVerificationSecret { get; set; } = string.Empty;
}
