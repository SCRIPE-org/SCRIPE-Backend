using System.Text.Json;

namespace API.Middleware;

/// <summary>
/// P5.2: httpOnly cookie middleware for secure refresh token storage.
///
/// Strategy:
/// - Login/Refresh responses: extract refreshToken from JSON body → set as httpOnly cookie → strip from response
/// - Refresh/Logout requests: read refreshToken from cookie → inject into request body
/// - Access token stays in response body (stored in memory via Zustand on frontend)
///
/// This middleware wraps existing auth endpoints without changing their internal logic.
/// </summary>
public class CookieAuthMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<CookieAuthMiddleware> _logger;

    private const string RefreshTokenCookieName = "nexora_refresh_token";

    // Auth endpoint patterns that return tokens (login, refresh, 2FA verify)
    private static readonly string[] TokenResponsePaths =
    {
        "/api/v1/auth/admin/login",
        "/api/v1/auth/admin/refresh",
        "/api/v1/auth/admin/2fa/verify",
        "/api/v1/auth/user/login",
        "/api/v1/auth/user/external-login",
        "/api/v1/auth/user/refresh",
        "/api/v1/auth/user/2fa/verify",
    };

    // Auth endpoint patterns that need refresh token from cookie
    private static readonly string[] CookieReadPaths =
    {
        "/api/v1/auth/admin/refresh",
        "/api/v1/auth/admin/logout",
        "/api/v1/auth/admin/sessions/revoke-all",
        "/api/v1/auth/user/refresh",
        "/api/v1/auth/user/logout",
    };

    public CookieAuthMiddleware(
        RequestDelegate next,
        IWebHostEnvironment env,
        ILogger<CookieAuthMiddleware> logger
    )
    {
        _next = next;
        _env = env;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";

        // Phase 1: Inject refresh token from cookie into request body for refresh/logout
        if (context.Request.Method == "POST" && IsMatchingPath(path, CookieReadPaths))
        {
            await InjectRefreshTokenFromCookie(context);
        }

        // Phase 2: Check if we need to intercept the response to set cookies
        var shouldIntercept =
            context.Request.Method == "POST" && IsMatchingPath(path, TokenResponsePaths);
        var isLogoutPath = path.EndsWith("/logout");

        if (!shouldIntercept && !isLogoutPath)
        {
            await _next(context);
            return;
        }

        if (isLogoutPath && context.Request.Method == "POST")
        {
            // For logout, clear the cookie after the request completes
            await _next(context);
            ClearRefreshTokenCookie(context);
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

                        // Strip refreshToken from response body (send only accessToken to frontend)
                        var modifiedResponse = StripRefreshToken(root);
                        var modifiedBytes = JsonSerializer.SerializeToUtf8Bytes(modifiedResponse);

                        context.Response.ContentLength = modifiedBytes.Length;
                        await originalBodyStream.WriteAsync(modifiedBytes);

                        _logger.LogDebug(
                            "P5.2: Refresh token moved to httpOnly cookie for {Path}",
                            path
                        );
                        return;
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "P5.2: Failed to parse auth response for cookie extraction");
            }
        }

        // Fallback: write original response
        memoryStream.Position = 0;
        await memoryStream.CopyToAsync(originalBodyStream);
    }

    private void SetRefreshTokenCookie(HttpContext context, string refreshToken)
    {
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = !_env.IsDevelopment(), // Secure in non-dev environments
            SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
            Path = "/api/v1/auth", // Only sent to auth endpoints
            MaxAge = TimeSpan.FromDays(7), // Match refresh token expiry
        };

        context.Response.Cookies.Append(RefreshTokenCookieName, refreshToken, cookieOptions);
    }

    private void ClearRefreshTokenCookie(HttpContext context)
    {
        context.Response.Cookies.Delete(
            RefreshTokenCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Path = "/api/v1/auth",
            }
        );
    }

    private async Task InjectRefreshTokenFromCookie(HttpContext context)
    {
        var cookieRefreshToken = context.Request.Cookies[RefreshTokenCookieName];
        if (string.IsNullOrEmpty(cookieRefreshToken))
            return;

        // Read existing body
        context.Request.EnableBuffering();
        var bodyText = await new StreamReader(context.Request.Body).ReadToEndAsync();
        context.Request.Body.Position = 0;

        try
        {
            // Parse existing body and inject/override refreshToken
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

            // Only inject if no refresh token already in body (backward compat)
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
            // If body can't be parsed, leave it as-is
            context.Request.Body.Position = 0;
        }
    }

    private static Dictionary<string, object?> StripRefreshToken(JsonElement root)
    {
        var result = new Dictionary<string, object?>();

        foreach (var prop in root.EnumerateObject())
        {
            var key = prop.Name;
            // Strip refresh token from response — keep everything else
            if (key.Equals("refreshToken", StringComparison.OrdinalIgnoreCase))
                continue;

            result[key] = prop.Value.ValueKind switch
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

    private static bool IsMatchingPath(string path, string[] patterns)
    {
        foreach (var pattern in patterns)
        {
            if (path.StartsWith(pattern, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}

/// <summary>
/// Extension method for middleware registration
/// </summary>
public static class CookieAuthMiddlewareExtensions
{
    public static IApplicationBuilder UseCookieAuth(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<CookieAuthMiddleware>();
    }
}
