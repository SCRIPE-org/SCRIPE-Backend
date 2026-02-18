using System.Security.Cryptography;

namespace API.Middleware;

/// <summary>
/// P6.1: CSRF Double-Submit Cookie validation middleware.
///
/// Strategy:
/// - On login, CookieAuthMiddleware sets a JS-readable csrf_token cookie
/// - Frontend reads the cookie, sends it back as X-CSRF-Token header
/// - This middleware validates: cookie value === header value
/// - Skips GET, HEAD, OPTIONS (safe methods) and unauthenticated requests
/// </summary>
public sealed class CsrfMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CsrfMiddleware> _logger;
    private const string CookieName = "csrf_token";
    private const string HeaderName = "X-CSRF-Token";

    public CsrfMiddleware(RequestDelegate next, ILogger<CsrfMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Skip safe methods — no CSRF risk
        var method = context.Request.Method;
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

        // Validate CSRF token: cookie must match header
        var cookieToken = context.Request.Cookies[CookieName];
        var headerToken = context.Request.Headers[HeaderName].FirstOrDefault();

        if (string.IsNullOrEmpty(cookieToken) || string.IsNullOrEmpty(headerToken))
        {
            _logger.LogWarning(
                "CSRF validation failed: missing {Detail} for {Method} {Path}",
                string.IsNullOrEmpty(cookieToken) ? "cookie" : "header",
                method,
                context.Request.Path
            );

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":403,"errorCode":"CSRF_VALIDATION_FAILED","message":"CSRF token validation failed"}"""
            );
            return;
        }

        if (
            !CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(cookieToken),
                System.Text.Encoding.UTF8.GetBytes(headerToken)
            )
        )
        {
            _logger.LogWarning(
                "CSRF validation failed: token mismatch for {Method} {Path}",
                method,
                context.Request.Path
            );

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":403,"errorCode":"CSRF_VALIDATION_FAILED","message":"CSRF token validation failed"}"""
            );
            return;
        }

        await _next(context);
    }

    /// <summary>
    /// Generate a cryptographically secure CSRF token (32 bytes, base64url encoded).
    /// Used by CookieAuthMiddleware when setting the csrf_token cookie.
    /// </summary>
    public static string GenerateToken()
    {
        return Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');
    }
}

/// <summary>
/// Extension methods for CSRF middleware registration
/// </summary>
public static class CsrfMiddlewareExtensions
{
    /// <summary>
    /// P6.1: Register CSRF double-submit cookie validation.
    /// Must be placed AFTER UseAuthentication/UseAuthorization.
    /// </summary>
    public static IApplicationBuilder UseCsrf(this IApplicationBuilder app)
    {
        return app.UseMiddleware<CsrfMiddleware>();
    }
}
