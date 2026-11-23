using System.Text.Json;
using System.Text.RegularExpressions;
using API.Extensions;
using Core.Infrastructure.Security;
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
    public string CookieName { get; set; } = "scr_refresh_token"; // Overridden at runtime via BrandingSettings.RefreshTokenCookie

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
            "/verify", // magic-link/verify, phone-otp/verify (role segment stripped by GetRouteSuffix)
            "/callback", // oidc/callback, saml/callback
            "/complete-workspace-selection", // oidc/complete-workspace-selection
            "/saml/callback",
            "/impersonate",
            "/stop-impersonation",
            "/authentication/verify", // passkeys/authentication/verify
            "/force-change-password", // rotates refresh cookie seamlessly in-session after mcp resolution
            "/change-password", // rotates refresh cookie in-place during authenticated password change
            "/register", // self-service signup — issues access + refresh tokens
        };

    /// <summary>
    /// Route suffixes where refresh token should be read from cookie
    /// and injected into the request body.
    /// </summary>
    public string[] CookieReadSuffixes { get; set; } =
        {
            "/refresh",
            "/logout",
            "/sessions/revoke-all",
            "/stop-impersonation",
            "/force-change-password",
            "/change-password",
        };

    /// <summary>
    /// Route suffixes that trigger cookie deletion on successful (2xx/3xx) responses.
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
public partial class CookieAuthMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<CookieAuthMiddleware> _logger;
    private readonly CookieAuthOptions _options;
    private readonly string _cookieName;
    private readonly string _oidcSessionCookieName;

    public CookieAuthMiddleware(
        RequestDelegate next,
        IWebHostEnvironment env,
        ILogger<CookieAuthMiddleware> logger,
        IOptions<CookieAuthOptions> options,
        IOptions<Core.Application.Settings.BrandingSettings> brandingOptions
    )
    {
        _next = next;
        _env = env;
        _logger = logger;
        _options = options.Value;
        _cookieName = brandingOptions.Value.RefreshTokenCookie;
        _oidcSessionCookieName = brandingOptions.Value.OidcSessionCookie;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";
        var prefix = _options.AuthPathPrefix.ToLowerInvariant();
        var isAdminChangePasswordRoute =
            context.Request.Method == "POST"
            && IsAdminChangePasswordPath(path);

        // Process POST requests under auth prefix OR self-service POST /api/v*/admins/{id}/change-password
        if (context.Request.Method != "POST" || (!path.StartsWith(prefix) && !isAdminChangePasswordRoute))
        {
            await _next(context);
            return;
        }

        // Get the path suffix after the auth prefix (e.g., "/admin/login" → "/login")
        var suffix = isAdminChangePasswordRoute
            ? "/change-password"
            : GetRouteSuffix(path, prefix);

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
            // Logout: clear cookies only when logout succeeded (2xx/3xx)
            await _next(context);
            if (context.Response.StatusCode is >= 200 and < 400)
            {
                ClearRefreshTokenCookie(context);
            }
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

        try
        {
            await _next(context);

            memoryStream.Position = 0;

            // Only process successful responses (200 OK)
            if (context.Response.StatusCode == 200)
            {
                try
                {
                    var responseBody = await new StreamReader(memoryStream).ReadToEndAsync();

                    // Guard: empty body is valid (e.g. 200 No-Content variants or timeouts);
                    // skip JSON parsing to avoid a noisy JsonReaderException.
                    if (string.IsNullOrWhiteSpace(responseBody))
                    {
                        memoryStream.Position = 0;
                        await memoryStream.CopyToAsync(originalBodyStream);
                        return;
                    }

                    using var doc = JsonDocument.Parse(responseBody);
                    var root = doc.RootElement;

                    if (
                        root.TryGetProperty("refreshToken", out var refreshTokenElement)
                        || root.TryGetProperty("RefreshToken", out refreshTokenElement)
                    )
                    {
                        var refreshToken = refreshTokenElement.GetString();

                        if (!string.IsNullOrEmpty(refreshToken))
                        {
                            var staySignedIn = false;
                            if (
                                root.TryGetProperty("staySignedIn", out var staySignedInElement)
                                || root.TryGetProperty("StaySignedIn", out staySignedInElement)
                            )
                            {
                                staySignedIn = staySignedInElement.ValueKind == JsonValueKind.True;
                            }

                            // Set httpOnly cookie with refresh token
                            var isSilentRefresh = string.Equals(
                                suffix,
                                "/refresh",
                                StringComparison.OrdinalIgnoreCase
                            );
                            SetRefreshTokenCookie(
                                context,
                                refreshToken,
                                staySignedIn,
                                clearSudoCookie: !isSilentRefresh
                            );

                            // Surgically remove refreshToken and staySignedIn using mutable JSON DOM.
                            // This preserves all serializer settings (camelCase, nulls, etc.)
                            // and avoids the double-encoding bug that manual Dictionary
                            // reconstruction caused with nested objects like userProfile.
                            var node = System
                                .Text.Json.Nodes.JsonNode.Parse(responseBody)!
                                .AsObject();
                            node.Remove("refreshToken");
                            node.Remove("RefreshToken");
                            node.Remove("staySignedIn");
                            node.Remove("StaySignedIn");
                            var modifiedBytes = JsonSerializer.SerializeToUtf8Bytes(node);

                            context.Response.ContentLength = modifiedBytes.Length;
                            await originalBodyStream.WriteAsync(modifiedBytes);

                            // Clear cookies only on successful (2xx/3xx) logout responses
                            if (
                                shouldClearCookie
                                && context.Response.StatusCode is >= 200 and < 400
                            )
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

            // Clear cookies on logout only when the downstream response succeeded (2xx/3xx)
            if (shouldClearCookie && context.Response.StatusCode is >= 200 and < 400)
            {
                ClearRefreshTokenCookie(context);
            }
        }
        finally
        {
            // Restore original response stream so callers and downstream handlers do not observe a disposed MemoryStream
            context.Response.Body = originalBodyStream;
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

    private void SetRefreshTokenCookie(
        HttpContext context,
        string refreshToken,
        bool staySignedIn,
        bool clearSudoCookie = true
    )
    {
        AuthCookiePolicy.AppendRefreshTokenCookie(
            context.Response,
            context,
            _env.IsDevelopment(),
            _cookieName,
            refreshToken,
            staySignedIn,
            _options.CookieMaxAge
        );

        // Invalidate any stale OIDC SSO cookie whenever a new SPA session is established so account
        // switches cannot keep serving the previous user from the browser OidcSession cookie.
        DeleteOidcSessionCookie(context);

        if (clearSudoCookie)
        {
            context.Response.ClearSudoCookie(context);
        }
    }

    private static bool IsAdminChangePasswordPath(string path) =>
        AdminChangePasswordPathRegex().IsMatch(path);

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?admins/[^/]+/change-password$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex AdminChangePasswordPathRegex();

    private void ClearRefreshTokenCookie(HttpContext context)
    {
        AuthCookiePolicy.ClearSessionCookies(
            context.Response,
            context,
            _env.IsDevelopment(),
            _cookieName,
            _oidcSessionCookieName
        );
    }

    private void DeleteOidcSessionCookie(HttpContext context)
    {
        if (context.Response.HasStarted || string.IsNullOrWhiteSpace(_oidcSessionCookieName))
            return;

        context.Response.Cookies.Delete(
            _oidcSessionCookieName,
            AuthCookiePolicy.CreateHttpOnlyCookieOptions(
                context,
                _env.IsDevelopment(),
                path: "/",
                preserveHttpsSecureInDev: true
            )
        );
    }

    private async Task InjectRefreshTokenFromCookie(HttpContext context)
    {
        var cookieRefreshToken = context.Request.Cookies[_cookieName];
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
