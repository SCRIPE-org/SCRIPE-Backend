namespace API.Middleware;

/// <summary>
/// Configuration options for <see cref="CookieAuthMiddleware"/>.
/// Registered in DI instead of hardcoding endpoint paths.
/// </summary>
public class CookieAuthOptions
{
    /// <summary>
    /// Base path prefix for all auth endpoints (e.g., <c>"/api/v1/auth"</c>).
    /// Any POST under this prefix is considered an auth endpoint.
    /// </summary>
    public string AuthPathPrefix { get; set; } = "/api/v1/auth";

    /// <summary>
    /// Cookie name for the refresh token (overridden at runtime via <c>BrandingSettings.RefreshTokenCookie</c>).
    /// </summary>
    public string CookieName { get; set; } = "scr_refresh_token";

    /// <summary>
    /// Cookie max age (should match refresh token expiry).
    /// </summary>
    public TimeSpan CookieMaxAge { get; set; } = TimeSpan.FromDays(7);

    /// <summary>
    /// Route suffixes that produce token responses (login, refresh, 2FA verify, SSO handoff).
    /// Matched against the remainder or stripped-role suffix under <see cref="AuthPathPrefix"/>.
    /// </summary>
    public string[] TokenResponseSuffixes { get; set; } =
    [
        "/login",
        "/refresh",
        "/external-login",
        "/2fa/verify",
        "/verify",
        "/callback",
        "/complete-workspace-selection",
        "/saml/callback",
        "/sso/handoff",
        "/impersonate",
        "/stop-impersonation",
        "/authentication/verify",
        "/force-change-password",
        "/change-password",
        "/register",
        "/complete-session",
    ];

    /// <summary>
    /// Route suffixes where refresh token should be read from cookie
    /// and injected into the request body (when absent).
    /// </summary>
    public string[] CookieReadSuffixes { get; set; } =
    [
        "/refresh",
        "/logout",
        "/sessions/revoke-all",
        "/stop-impersonation",
        "/force-change-password",
        "/change-password",
    ];

    /// <summary>
    /// Route suffixes that trigger cookie deletion on successful (<c>2xx</c>/<c>3xx</c>) responses.
    /// </summary>
    public string[] CookieClearSuffixes { get; set; } = ["/logout"];
}
