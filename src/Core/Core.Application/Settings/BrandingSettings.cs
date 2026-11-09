namespace Core.Application.Settings;

/// <summary>
/// Central branding settings that control the platform identity across all layers.
/// Change these values to rebrand the entire platform — zero code changes needed.
/// Bound from appsettings.json "Branding" section.
/// </summary>
public class BrandingSettings
{
    public const string SectionName = "Branding";

    /// <summary>Display name of the platform (e.g. "SCRIPE", "MyPlatform")</summary>
    public string PlatformName { get; set; } = "SCRIPE";

    /// <summary>OpenTelemetry service name, Swagger titles, report headers</summary>
    public string ServiceName { get; set; } = "SCRIPE";

    /// <summary>Prefix for cookies (e.g. "scripe" → "scr_refresh_token")</summary>
    public string CookiePrefix { get; set; } = "scripe";

    /// <summary>Redis/cache instance prefix (e.g. "SCRIPE:")</summary>
    public string CacheInstanceName { get; set; } = "SCRIPE:";

    /// <summary>Environment variable prefix (e.g. "SCRIPE_")</summary>
    public string EnvironmentPrefix { get; set; } = "SCRIPE_";

    /// <summary>Prefix for telemetry metric/tag names (e.g. "scripe.http.requests.total")</summary>
    public string MetricsPrefix { get; set; } = "scripe";

    /// <summary>Webhook User-Agent header (e.g. "SCRIPE-Webhook/1.0")</summary>
    public string WebhookUserAgent { get; set; } = "SCRIPE-Webhook/1.0";

    /// <summary>OAuth client ID prefix (e.g. "scr_")</summary>
    public string OAuthClientPrefix { get; set; } = "scr_";

    /// <summary>GitHub/contact URL for Swagger</summary>
    public string ContactUrl { get; set; } = "https://github.com/scripe";

    // ─── Computed helpers ──────────────────────────────────────────
    public string RefreshTokenCookie => $"{CookiePrefix}_refresh_token";
    public string AuthStateCookie => $"{CookiePrefix}_auth_state";
    public string OidcSessionCookie => $"{CookiePrefix}.oidc.session";
    public string ImpersonatingKey => $"{CookiePrefix}_impersonating";
    public string LocaleCachePrefix => $"{CookiePrefix}:locale";
    public string AuthBroadcastChannel => $"{CookiePrefix}_auth";
}
