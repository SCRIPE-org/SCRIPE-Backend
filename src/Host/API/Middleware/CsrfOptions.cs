namespace API.Middleware;

/// <summary>
/// Configuration options for enterprise-grade CSRF middleware.
/// </summary>
public class CsrfOptions
{
    /// <summary>
    /// HMAC secret key for signing CSRF tokens.
    /// Must be at least 32 bytes (256-bit). Injected from Csrf:Secret in appsettings.
    /// </summary>
    public string HmacSecret { get; set; } = string.Empty;

    /// <summary>
    /// Header name the frontend must echo back with the signed token value.
    /// </summary>
    public string HeaderName { get; set; } = "X-CSRF-Token";

    /// <summary>
    /// Cookie max age. Should span a session.
    /// </summary>
    public TimeSpan CookieMaxAge { get; set; } = TimeSpan.FromHours(12);

    /// <summary>
    /// Trusted origins for cross-origin SPA requests.
    /// Loaded from Cors:AllowedOrigins configuration.
    /// Requests from these origins with Sec-Fetch-Mode: cors are allowed through Layer 1.
    /// </summary>
    public HashSet<string> TrustedOrigins { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// When true (Development / Testing), also trusts <c>http(s)://localhost:3000</c> and
    /// <c>http(s)://*.localhost:3000</c> to stay aligned with the Development CORS policy.
    /// </summary>
    public bool AllowDevelopmentLocalhostOrigins { get; set; }

    /// <summary>
    /// Path prefixes to skip CSRF validation entirely.
    /// Only endpoints with their own cryptographic CSRF / signature mechanism or external
    /// cross-site IdP/SP browser form POSTs belong here; SPA endpoints such as
    /// <c>/api/v1/auth/oidc/callback</c>, <c>/api/v1/auth/oidc/complete-workspace-selection</c>,
    /// and <c>/api/v1/auth/admin/external-logins/initiate-link</c> MUST remain CSRF-protected.
    /// </summary>
    public string[] ExcludedPathPrefixes { get; set; } =
    [
        "/hubs/", // SignalR — uses connection negotiation
        "/api/v1/auth/saml/acs/", // SAML ACS — external IdP cross-site form POST; RelayState is single-use server ticket
        "/api/v1/auth/saml/sso", // SAML IdP SSO — external SP HTTP-POST AuthnRequest
        "/api/v1/auth/saml/slo", // SAML SLO — external IdP/SP cross-site logout POST
        "/.well-known/", // OpenID discovery (GET-only, excluded for safety)
        "/connect/", // OpenIddict — /connect/authorize uses consent_ticket; /connect/token is OAuth2 client/PKCE
        "/api/v1/webhooks/incoming/", // Incoming webhooks — use HMAC signature auth
        "/api/paymob-webhooks", // Paymob webhook — HMAC-SHA512 signature auth (no browser CSRF token)
        "/api/paypal-webhooks", // PayPal webhook — PayPal signature verification (no browser CSRF token)
    ];

    /// <summary>
    /// The __Host- cookie name (production) enforces Secure, Path=/, no Domain.
    /// Always use __Host- prefix — OWASP standard.
    /// </summary>
    public string CookieName => "__Host-XSRF-TOKEN";
}
