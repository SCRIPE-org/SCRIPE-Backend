using System.Text.Json;
using Microsoft.Extensions.Options;

namespace API.Middleware;

/// <summary>
/// Configuration options for CookieAuth middleware.
/// Registered in DI instead of hardcoding endpoint paths.
/// </summary>
public class CookieAuthOptions
{
    /// <summary>
    /// Base path prefix for all auth endpoints (e.g., "/api/v1/auth").
    /// Any POST under this prefix is considered an auth endpoint.
    /// </summary>
    public string AuthPathPrefix { get; set; } = "/api/v1/auth";

    /// <summary>
    /// Cookie name for the refresh token
    /// </summary>
    public string CookieName { get; set; } = "nexora_refresh_token";

    /// <summary>
    /// Cookie max age (should match refresh token expiry)
    /// </summary>
    public TimeSpan CookieMaxAge { get; set; } = TimeSpan.FromDays(7);

    /// <summary>
    /// Route suffixes that produce token responses (login, refresh, 2FA verify).
    /// These are matched as path suffixes under AuthPathPrefix.
    /// </summary>
    public string[] TokenResponseSuffixes { get; set; } =
        {
            "/login",
            "/refresh",
            "/external-login",
            "/2fa/verify",
            "/impersonate",
            "/stop-impersonation",
        };

    /// <summary>
    /// Route suffixes where refresh token should be read from cookie
    /// and injected into the request body.
    /// </summary>
    public string[] CookieReadSuffixes { get; set; } =
        { "/refresh", "/logout", "/sessions/revoke-all", "/stop-impersonation" };

    /// <summary>
    /// Route suffixes that trigger cookie deletion on response.
    /// </summary>
    public string[] CookieClearSuffixes { get; set; } = { "/logout" };
}

/// <summary>
/// P5.2: httpOnly cookie middleware for secure refresh token storage.
///
/// Strategy:
/// - Token response endpoints: extract refreshToken from JSON body → set as httpOnly cookie → strip from response
/// - Cookie-read endpoints: read refreshToken from cookie → inject into request body
/// - Cookie-clear endpoints: clear the httpOnly cookie after the request completes
/// - Access token stays in response body (stored in memory on frontend)
///
/// All endpoint matching is convention-based via CookieAuthOptions — no hardcoded paths.
/// </summary>
public class CookieAuthMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<CookieAuthMiddleware> _logger;
    private readonly CookieAuthOptions _options;

    public CookieAuthMiddleware(
        RequestDelegate next,
        IWebHostEnvironment env,
        ILogger<CookieAuthMiddleware> logger,
        IOptions<CookieAuthOptions> options
    )
    {
        _next = next;
        _env = env;
        _logger = logger;
        _options = options.Value;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";
        var prefix = _options.AuthPathPrefix.ToLowerInvariant();

        // Only process POST requests under the auth path prefix
        if (context.Request.Method != "POST" || !path.StartsWith(prefix))
        {
            await _next(context);
            return;
        }

        // Get the path suffix after the auth prefix (e.g., "/admin/login" → "/login")
        var suffix = GetRouteSuffix(path, prefix);

        var shouldInjectCookie = MatchesSuffix(suffix, _options.CookieReadSuffixes);
        var shouldInterceptResponse = MatchesSuffix(suffix, _options.TokenResponseSuffixes);
        var shouldClearCookie = MatchesSuffix(suffix, _options.CookieClearSuffixes);

        // Phase 1: Inject refresh token from cookie into request body
        if (shouldInjectCookie)
        {
            await InjectRefreshTokenFromCookie(context);
        }

        // Phase 2: Handle response interception
        if (shouldClearCookie && !shouldInterceptResponse)
        {
            // Logout: clear cookie after request completes
            await _next(context);
            ClearRefreshTokenCookie(context);
            return;
        }

        if (!shouldInterceptResponse)
        {
            await _next(context);
            return;
        }

        // Intercept response to extract refresh token and set cookie
        var originalBodyStream = context.Response.Body;
        using var memoryStream = new MemoryStream();
        context.Response.Body = memoryStream;

        await _next(context);

        memoryStream.Position = 0;

        // Only process successful responses (200 OK)
        if (context.Response.StatusCode == 200)
        {
            try
            {
                var responseBody = await new StreamReader(memoryStream).ReadToEndAsync();
                var doc = JsonDocument.Parse(responseBody);
                var root = doc.RootElement;

                if (
                    root.TryGetProperty("refreshToken", out var refreshTokenElement)
                    || root.TryGetProperty("RefreshToken", out refreshTokenElement)
                )
                {
                    var refreshToken = refreshTokenElement.GetString();

                    if (!string.IsNullOrEmpty(refreshToken))
                    {
                        // Set httpOnly cookie with refresh token
                        SetRefreshTokenCookie(context, refreshToken);

                        // Strip refreshToken from response body
                        var modifiedResponse = StripRefreshToken(root);
                        var modifiedBytes = JsonSerializer.SerializeToUtf8Bytes(modifiedResponse);

                        context.Response.ContentLength = modifiedBytes.Length;
                        await originalBodyStream.WriteAsync(modifiedBytes);

                        // Clear cookie on logout even if response had a token
                        if (shouldClearCookie)
                        {
                            ClearRefreshTokenCookie(context);
                        }

                        _logger.LogDebug(
                            "CookieAuth: Refresh token moved to httpOnly cookie for {Path}",
                            path
                        );
                        return;
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(
                    ex,
                    "CookieAuth: Failed to parse auth response for cookie extraction"
                );
            }
        }

        // Fallback: write original response
        memoryStream.Position = 0;
        await memoryStream.CopyToAsync(originalBodyStream);

        // Still clear cookie on logout even if response wasn't 200
        if (shouldClearCookie)
        {
            ClearRefreshTokenCookie(context);
        }
    }

    /// <summary>
    /// Extract the route suffix after the auth prefix, ignoring role segments like /admin/ or /user/.
    /// e.g., "/api/v1/auth/admin/login" → "/login"
    ///       "/api/v1/auth/user/2fa/verify" → "/2fa/verify"
    /// </summary>
    private static string GetRouteSuffix(string path, string prefix)
    {
        var remainder = path[prefix.Length..]; // e.g., "/admin/login"
        if (string.IsNullOrEmpty(remainder))
            return "";

        // Skip the role segment (first segment after prefix: /admin/, /user/, etc.)
        var secondSlash = remainder.IndexOf('/', 1);
        return secondSlash >= 0 ? remainder[secondSlash..] : remainder;
    }

    /// <summary>
    /// Check if a suffix matches any of the configured patterns.
    /// Uses StartsWith instead of exact match to support parameterized routes
    /// like /impersonate/{id}.
    /// </summary>
    private static bool MatchesSuffix(string suffix, string[] patterns)
    {
        foreach (var pattern in patterns)
        {
            if (suffix.StartsWith(pattern, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void SetRefreshTokenCookie(HttpContext context, string refreshToken)
    {
        context.Response.Cookies.Append(
            _options.CookieName,
            refreshToken,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Path = "/", // Must be "/" so Next.js middleware can read it for server-side route guard
                MaxAge = _options.CookieMaxAge,
            }
        );

        // P6.1: Set JS-readable CSRF token cookie for double-submit pattern
        context.Response.Cookies.Append(
            "csrf_token",
            CsrfMiddleware.GenerateToken(),
            new CookieOptions
            {
                HttpOnly = false, // JS must read this to send as header
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Path = "/",
                MaxAge = _options.CookieMaxAge,
            }
        );
    }

    private void ClearRefreshTokenCookie(HttpContext context)
    {
        context.Response.Cookies.Delete(
            _options.CookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Path = "/", // Must match the Set path exactly
            }
        );

        // P6.1: Also clear the CSRF token cookie on logout
        context.Response.Cookies.Delete(
            "csrf_token",
            new CookieOptions
            {
                HttpOnly = false,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Path = "/",
            }
        );
    }

    private async Task InjectRefreshTokenFromCookie(HttpContext context)
    {
        var cookieRefreshToken = context.Request.Cookies[_options.CookieName];
        if (string.IsNullOrEmpty(cookieRefreshToken))
            return;

        context.Request.EnableBuffering();
        var bodyText = await new StreamReader(context.Request.Body).ReadToEndAsync();
        context.Request.Body.Position = 0;

        try
        {
            Dictionary<string, object> bodyDict;

            if (!string.IsNullOrWhiteSpace(bodyText))
            {
                bodyDict =
                    JsonSerializer.Deserialize<Dictionary<string, object>>(bodyText)
                    ?? new Dictionary<string, object>();
            }
            else
            {
                bodyDict = new Dictionary<string, object>();
            }

            // Inject refresh token from cookie
            if (!bodyDict.ContainsKey("refreshToken") && !bodyDict.ContainsKey("RefreshToken"))
            {
                bodyDict["refreshToken"] = cookieRefreshToken;
            }

            var modifiedBody = JsonSerializer.SerializeToUtf8Bytes(bodyDict);
            context.Request.Body = new MemoryStream(modifiedBody);
            context.Request.ContentLength = modifiedBody.Length;
            context.Request.ContentType = "application/json";
        }
        catch (JsonException)
        {
            context.Request.Body.Position = 0;
        }
    }

    private static Dictionary<string, object?> StripRefreshToken(JsonElement root)
    {
        var result = new Dictionary<string, object?>();

        foreach (var prop in root.EnumerateObject())
        {
            if (prop.Name.Equals("refreshToken", StringComparison.OrdinalIgnoreCase))
                continue;

            result[prop.Name] = prop.Value.ValueKind switch
            {
                JsonValueKind.String => prop.Value.GetString(),
                JsonValueKind.Number => prop.Value.GetDecimal(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null => null,
                _ => prop.Value.GetRawText(),
            };
        }

        return result;
    }
}

/// <summary>
/// Extension methods for CookieAuth middleware registration
/// </summary>
public static class CookieAuthMiddlewareExtensions
{
    /// <summary>
    /// Register CookieAuth middleware with default options.
    /// Options can also be configured via DI: services.Configure&lt;CookieAuthOptions&gt;(...)
    /// </summary>
    public static IApplicationBuilder UseCookieAuth(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<CookieAuthMiddleware>();
    }
}
