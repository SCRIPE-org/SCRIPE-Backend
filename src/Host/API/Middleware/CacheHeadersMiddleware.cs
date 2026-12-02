using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace API.Middleware;

/// <summary>
/// Enforces RFC 6749 §5.1 / OWASP ASVS V3.4 &amp; V8.1 cache-control headers across API, OIDC, and
/// OpenIddict endpoints, guaranteeing token-bearing <c>GET</c>/<c>POST</c> responses emit
/// <c>Cache-Control: no-store, no-cache</c> and <c>Pragma: no-cache</c> and preventing private
/// tenant media paths from ever receiving <c>Cache-Control: public</c>.
/// </summary>
public sealed partial class CacheHeadersMiddleware
{
    private static readonly string[] PrivateMediaPrefixes =
    [
        "/api/files/images",
        "/api/files/videos",
        "/api/files/pdfs",
        "/api/files/profile-images",
        "/api/files/admin-images",
    ];

    private static readonly string[] SessionCookieNames =
    [
        "scr_refresh_token",
        "scripe_refresh_token",
        "scr.oidc.session",
        "scripe.oidc.session",
        "scripe_sudo_token",
        "scr_guest_session",
    ];

    private readonly RequestDelegate _next;
    private readonly CacheHeadersOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="CacheHeadersMiddleware"/> class.
    /// </summary>
    /// <param name="next">The next middleware delegate in the HTTP pipeline.</param>
    /// <param name="options">Optional cache rule configuration.</param>
    public CacheHeadersMiddleware(RequestDelegate next, CacheHeadersOptions? options = null)
    {
        _next = next;
        _options = options ?? new CacheHeadersOptions();
    }

    /// <summary>
    /// Registers a <see cref="HttpResponse.OnStarting(Func{Task})"/> callback to apply strict
    /// cache-prevention headers before response headers are flushed to the transport.
    /// </summary>
    /// <param name="context">The active <see cref="HttpContext"/>.</param>
    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            ApplyCacheHeaders(context);
            return Task.CompletedTask;
        });

        await _next(context);
    }

    private void ApplyCacheHeaders(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        if (IsStrictNoStoreAuthOrIdentityPath(path) || HasAmbientAuthCredentials(context.Request))
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            context.Response.Headers.Pragma = "no-cache";
            return;
        }

        var isReadMethod =
            HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);

        if (
            isReadMethod
            && context.Response.StatusCode < StatusCodes.Status400BadRequest
            && !IsPrivateMediaOrDownloadPath(path)
        )
        {
            foreach (var rule in _options.Rules)
            {
                if (path.StartsWith(rule.PathPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    var visibility =
                        rule.AllowPublicCache && !HasAmbientAuthCredentials(context.Request)
                            ? "public"
                            : "private";
                    context.Response.Headers.CacheControl =
                        $"{visibility}, max-age={Math.Max(0, rule.MaxAgeSeconds)}";
                    return;
                }
            }
        }

        if (IsApiOrPrivateMediaPath(path))
        {
            var existingCacheControl = context.Response.Headers.CacheControl.ToString();
            if (string.IsNullOrWhiteSpace(existingCacheControl))
            {
                context.Response.Headers.CacheControl = "no-store";
            }
            else if (
                IsPrivateMediaOrDownloadPath(path)
                && (
                    existingCacheControl.Contains("public", StringComparison.OrdinalIgnoreCase)
                    || (
                        !existingCacheControl.Contains(
                            "no-store",
                            StringComparison.OrdinalIgnoreCase
                        )
                        && !existingCacheControl.Contains(
                            "private",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                )
            )
            {
                context.Response.Headers.CacheControl = "no-store";
            }
        }
    }

    private static bool IsStrictNoStoreAuthOrIdentityPath(string path) =>
        path.StartsWith("/connect/", StringComparison.OrdinalIgnoreCase)
        || string.Equals(path, "/connect", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/oidc/", StringComparison.OrdinalIgnoreCase)
        || string.Equals(path, "/oidc", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/plugin-api/", StringComparison.OrdinalIgnoreCase)
        || string.Equals(path, "/plugin-api", StringComparison.OrdinalIgnoreCase)
        || AuthAccountOrGuestApiRegex().IsMatch(path)
        || AdminChangePasswordPathRegex().IsMatch(path);

    private static bool IsPrivateMediaOrDownloadPath(string path) =>
        Array.Exists(
            PrivateMediaPrefixes,
            prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        ) || DownloadsApiRegex().IsMatch(path);

    private static bool IsApiOrPrivateMediaPath(string path) =>
        path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
        || string.Equals(path, "/api", StringComparison.OrdinalIgnoreCase)
        || IsPrivateMediaOrDownloadPath(path);

    private static bool HasAmbientAuthCredentials(HttpRequest request) =>
        request.Headers.ContainsKey("Authorization")
        || request.Headers.ContainsKey("X-API-Key")
        || request.Headers.ContainsKey("X-Guest-Session")
        || request.Headers.ContainsKey("Cookie")
        || request.Cookies.Count > 0
        || Array.Exists(SessionCookieNames, name => request.Cookies.ContainsKey(name));

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?(?:auth|account|venue/guest)(?:/|$)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex AuthAccountOrGuestApiRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?admins/[^/]+/change-password(?:/|$)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex AdminChangePasswordPathRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?downloads(?:/|$)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex DownloadsApiRegex();
}
