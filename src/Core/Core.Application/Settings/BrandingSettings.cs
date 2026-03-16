namespace Core.Application.Settings;

/// <summary>
/// Central branding settings that control the platform identity across all layers.
/// Change these values to rebrand the entire platform — zero code changes needed.
/// Bound from appsettings.json "Branding" section.
/// </summary>
public class BrandingSettings
{
    public const string SectionName = "Branding";
    /// <summary>Display name of the platform (e.g. "NEXORA", "MyPlatform")</summary>
    public string PlatformName { get; set; } = "NEXORA";

    /// <summary>OpenTelemetry service name, Swagger titles, report headers</summary>
    public string ServiceName { get; set; } = "NEXORA";

    /// <summary>Prefix for cookies (e.g. "nexora" → "nexora_refresh_token")</summary>
    public string CookiePrefix { get; set; } = "nexora";

    /// <summary>Redis/cache instance prefix (e.g. "NEXORA:")</summary>
    public string CacheInstanceName { get; set; } = "NEXORA:";

    /// <summary>Environment variable prefix (e.g. "NEXORA_")</summary>
    public string EnvironmentPrefix { get; set; } = "NEXORA_";

    /// <summary>Prefix for telemetry metric/tag names (e.g. "nexora.http.requests.total")</summary>
    public string MetricsPrefix { get; set; } = "nexora";

    /// <summary>Webhook User-Agent header (e.g. "NEXORA-Webhook/1.0")</summary>
    public string WebhookUserAgent { get; set; } = "NEXORA-Webhook/1.0";

    /// <summary>OAuth client ID prefix (e.g. "nexora_")</summary>
    public string OAuthClientPrefix { get; set; } = "nexora_";

    /// <summary>GitHub/contact URL for Swagger</summary>
    public string ContactUrl { get; set; } = "https://github.com/nexora";

    // ─── Computed helpers ──────────────────────────────────────────
    public string RefreshTokenCookie => $"{CookiePrefix}_refresh_token";
    public string AuthStateCookie => $"{CookiePrefix}_auth_state";
    public string OidcSessionCookie => $"{CookiePrefix}.oidc.session";
    public string ImpersonatingKey => $"{CookiePrefix}_impersonating";
    public string LocaleCachePrefix => $"{CookiePrefix}:locale";
    public string AuthBroadcastChannel => $"{CookiePrefix}_auth";
}
