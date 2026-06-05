using System.Security.Cryptography;

namespace API.Middleware;

/// <summary>
/// Configuration options for CSRF middleware.
/// </summary>
public class CsrfOptions
{
    /// <summary>
    /// Cookie name for the CSRF token.
    /// Must NOT be httpOnly so frontend JavaScript can read it.
    /// </summary>
    public string CookieName { get; set; } = "XSRF-TOKEN";

    /// <summary>
    /// Header name the frontend must send with the token value.
    /// </summary>
    public string HeaderName { get; set; } = "X-CSRF-Token";

    /// <summary>
    /// Cookie max age. Set long enough for a session.
    /// </summary>
    public TimeSpan CookieMaxAge { get; set; } = TimeSpan.FromHours(12);

    /// <summary>
    /// Path prefixes to skip CSRF validation (e.g., SignalR hubs, OIDC callbacks, webhooks).
    /// These paths are excluded because they either use their own CSRF protection
    /// or are server-to-server calls.
    /// </summary>
    public string[] ExcludedPathPrefixes { get; set; } =
    [
        "/hubs/",           // SignalR hubs use their own connection negotiation
        "/api/v1/oidc/",    // OIDC flows use state parameter for CSRF
        "/api/v1/saml/",    // SAML flows use RelayState for CSRF
        "/.well-known/",    // OpenID discovery endpoints (GET-only, but excluded for safety)
        "/connect/",        // OpenIddict endpoints use consent_ticket for CSRF protection
    ];
}

/// <summary>
/// S0.15: CSRF Protection middleware — Double-Submit Cookie pattern.
///
/// Strategy:
/// - Every response sets a XSRF-TOKEN cookie (NOT httpOnly, so frontend JS can read it)
/// - Frontend reads the cookie and sends its value as X-CSRF-Token header on mutations
/// - Middleware validates that header value matches cookie value
/// - Skips safe methods (GET, HEAD, OPTIONS), unauthenticated requests, and excluded paths
///
/// Why double-submit cookie works:
/// - An attacker on evil.com cannot read cookies from api.scripe.com (same-origin policy)
/// - So the attacker cannot forge the X-CSRF-Token header
/// - Even with SameSite=None, the cookie is sent by the browser but the attacker
///   cannot read it to set the header
/// </summary>
public sealed class CsrfMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CsrfMiddleware> _logger;
    private readonly CsrfOptions _options;

    public CsrfMiddleware(
        RequestDelegate next,
        ILogger<CsrfMiddleware> logger,
        CsrfOptions options
    )
    {
        _next = next;
        _logger = logger;
        _options = options;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? "";

        // Ensure CSRF cookie exists on EVERY response (all methods, not just safe ones).
        // The cookie must be set before the frontend can make its first mutation.
        EnsureCsrfCookie(context);

        // Skip safe methods — they don't mutate state
        if (
            HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
        )
        {
            await _next(context);
            return;
        }

        // Skip unauthenticated requests — CSRF only matters for cookie-authenticated sessions
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        // Skip requests authenticated via Bearer token (Authorization: Bearer <JWT>).
        // CSRF attacks exploit the browser's automatic cookie-sending behavior —
        // an attacker on evil.com can trigger a request to api.scripe.com and the browser
        // will attach cookies automatically. But the attacker CANNOT read or forge the
        // Authorization header, so Bearer-authenticated requests are inherently CSRF-proof.
        //
        // Additionally, when frontend (app.scripe.org) and backend (onrender.com) are on
        // different origins, the double-submit cookie pattern cannot work because JavaScript
        // on one domain cannot read cookies set by another domain via document.cookie.
        var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
        if (!string.IsNullOrEmpty(authHeader) &&
            authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // Skip excluded paths (SignalR, OIDC, SAML, webhooks)
        foreach (var prefix in _options.ExcludedPathPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                await _next(context);
                return;
            }
        }

        // ─── CSRF Validation ───────────────────────────────────────────
        var cookieToken = context.Request.Cookies[_options.CookieName];
        var headerToken = context.Request.Headers[_options.HeaderName].FirstOrDefault();

        if (string.IsNullOrEmpty(cookieToken) || string.IsNullOrEmpty(headerToken))
        {
            _logger.LogWarning(
                "CSRF validation failed: missing {Missing} for {Method} {Path}",
                string.IsNullOrEmpty(cookieToken) ? "cookie" : "header",
                method,
                path
            );

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":403,"errorCode":"CSRF_VALIDATION_FAILED","message":"CSRF token missing or invalid"}"""
            );
            return;
        }

        // Constant-time comparison to prevent timing attacks
        if (!CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(cookieToken),
            System.Text.Encoding.UTF8.GetBytes(headerToken)))
        {
            _logger.LogWarning(
                "CSRF validation failed: token mismatch for {Method} {Path}",
                method,
                path
            );

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":403,"errorCode":"CSRF_TOKEN_MISMATCH","message":"CSRF token mismatch"}"""
            );
            return;
        }

        await _next(context);
    }

    /// <summary>
    /// Ensure CSRF cookie exists. Generate a new one if missing.
    /// Cookie is NOT httpOnly so frontend JavaScript can read it and send as header.
    /// </summary>
    private void EnsureCsrfCookie(HttpContext context)
    {
        if (context.Request.Cookies.ContainsKey(_options.CookieName))
            return;

        var token = GenerateCsrfToken();

        var isDev = context.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment();

        context.Response.Cookies.Append(
            _options.CookieName,
            token,
            new CookieOptions
            {
                HttpOnly = false,   // Frontend JS must read this cookie
                Secure = !isDev,    // HTTPS-only in production
                SameSite = isDev ? SameSiteMode.Lax : SameSiteMode.None,  // Match auth cookie policy
                Path = "/",
                MaxAge = _options.CookieMaxAge,
            }
        );
    }

    /// <summary>
    /// Generate a cryptographically secure random CSRF token (32 bytes → 64 hex chars).
    /// </summary>
    private static string GenerateCsrfToken()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    }
}

/// <summary>
/// Extension methods for CSRF middleware registration.
/// </summary>
public static class CsrfMiddlewareExtensions
{
    /// <summary>
    /// S0.15: Register CSRF protection middleware.
    /// Must be placed AFTER UseAuthentication and BEFORE UseAuthorization.
    /// </summary>
    public static IApplicationBuilder UseCsrfProtection(
        this IApplicationBuilder app,
        Action<CsrfOptions>? configure = null
    )
    {
        var options = new CsrfOptions();
        configure?.Invoke(options);
        return app.UseMiddleware<CsrfMiddleware>(options);
    }
}
