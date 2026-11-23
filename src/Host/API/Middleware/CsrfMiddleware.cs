using System.IdentityModel.Tokens.Jwt;
using System.Text;

namespace API.Middleware;

/// <summary>
/// Enterprise-grade CSRF Protection Middleware implementing OWASP Signed Double-Submit Cookie
/// with Sec-Fetch-Metadata + always-on Origin validation (including dynamic verified tenant custom
/// domains via <see cref="API.Security.CorsOriginValidator.IsOriginOrVerifiedDomainAllowedAsync"/>),
/// cookie-consuming <c>[AllowAnonymous]</c> endpoint protection, Bearer/API-Key/Relay bypass,
/// and <c>__Host-</c> cookie enforcement.
/// </summary>
public sealed partial class CsrfMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CsrfMiddleware> _logger;
    private readonly CsrfOptions _options;
    private readonly byte[] _hmacKeyBytes;

    /// <summary>
    /// Initializes a new instance of <see cref="CsrfMiddleware"/>.
    /// </summary>
    public CsrfMiddleware(RequestDelegate next, ILogger<CsrfMiddleware> logger, CsrfOptions options)
    {
        _next = next;
        _logger = logger;
        _options = options;

        if (string.IsNullOrWhiteSpace(options.HmacSecret))
            throw new InvalidOperationException(
                "CSRF HMAC secret is not configured. Set 'Csrf:Secret' in appsettings.json to a minimum 32-character random string."
            );

        _hmacKeyBytes = Encoding.UTF8.GetBytes(options.HmacSecret);
    }

    /// <summary>
    /// Issues a signed CSRF token response header/cookie and enforces multi-layer CSRF checks
    /// on state-changing requests.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? string.Empty;

        IssueSignedCsrfToken(context);

        if (
            HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
        )
        {
            await _next(context);
            return;
        }

        foreach (var prefix in _options.ExcludedPathPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                await _next(context);
                return;
            }
        }

        // Layer 1: Sec-Fetch-Metadata + unconditional Origin validation whenever Origin is supplied
        var secFetchSite = context.Request.Headers["Sec-Fetch-Site"].FirstOrDefault();
        var secFetchMode = context.Request.Headers["Sec-Fetch-Mode"].FirstOrDefault();
        var isCrossSite = string.Equals(
            secFetchSite,
            "cross-site",
            StringComparison.OrdinalIgnoreCase
        );

        if (
            isCrossSite
            && !string.Equals(secFetchMode, "cors", StringComparison.OrdinalIgnoreCase)
        )
        {
            _logger.LogWarning(
                "CSRF blocked by Sec-Fetch-Metadata: cross-site + {Mode} for {Method} {Path}",
                secFetchMode ?? "(none)",
                method,
                path
            );
            await WriteForbiddenAsync(
                context,
                "CSRF_CROSS_SITE_BLOCKED",
                "Cross-site non-CORS requests are not allowed."
            );
            return;
        }

        var origin = context.Request.Headers.Origin.FirstOrDefault();
        var originVerifiedTrusted = false;
        if (!string.IsNullOrEmpty(origin) || isCrossSite)
        {
            var isSameOriginBrowserCall =
                string.Equals(secFetchSite, "same-origin", StringComparison.OrdinalIgnoreCase)
                && IsSameRequestAuthority(context, origin);

            originVerifiedTrusted =
                !string.IsNullOrEmpty(origin)
                && (isSameOriginBrowserCall || await IsOriginTrustedAsync(context, origin));

            if (!originVerifiedTrusted)
            {
                _logger.LogWarning(
                    "CSRF blocked: untrusted origin {Origin} (Sec-Fetch-Site={SecFetchSite}) for {Method} {Path}",
                    origin ?? "(none)",
                    secFetchSite ?? "(none)",
                    method,
                    path
                );
                await WriteForbiddenAsync(
                    context,
                    "CSRF_UNTRUSTED_ORIGIN",
                    "Request origin is not in the trusted origins list."
                );
                return;
            }
        }

        // Layer 2: Bearer, API Key & HMAC-authenticated Session Relay bypass
        var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
        if (
            !string.IsNullOrEmpty(authHeader)
            && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        )
        {
            await _next(context);
            return;
        }

        if (
            string.Equals(
                context.User.Identity?.AuthenticationType,
                "ApiKeyAuthentication",
                StringComparison.Ordinal
            )
        )
        {
            await _next(context);
            return;
        }

        if (
            context.Items.TryGetValue(
                SessionRelayAuthenticator.AuthenticatedContextKey,
                out var relayObj
            )
            && relayObj is true
        )
        {
            await _next(context);
            return;
        }

        // Layer 2.5: Unauthenticated requests bypass UNLESS consuming/clearing a browser session cookie
        if (context.User.Identity?.IsAuthenticated != true)
        {
            if (IsCookieConsumingRequest(context, path))
            {
                var cookieHeaderToken = context.Request.Headers[_options.HeaderName].FirstOrDefault();
                var hasValidCsrfToken =
                    !string.IsNullOrEmpty(cookieHeaderToken)
                    && ValidateHmacToken(cookieHeaderToken, string.Empty);

                if (!originVerifiedTrusted && !hasValidCsrfToken)
                {
                    _logger.LogWarning(
                        "CSRF blocked: cookie-consuming request without trusted Origin or valid CSRF token for {Method} {Path}",
                        method,
                        path
                    );
                    await WriteForbiddenAsync(
                        context,
                        "CSRF_COOKIE_ORIGIN_REQUIRED",
                        "Cookie-authenticated session endpoints require a trusted Origin header or valid CSRF token."
                    );
                    return;
                }
            }

            await _next(context);
            return;
        }

        // Layer 3: HMAC Signed Double-Submit Cookie validation
        var headerToken = context.Request.Headers[_options.HeaderName].FirstOrDefault();
        if (string.IsNullOrEmpty(headerToken))
        {
            _logger.LogWarning(
                "CSRF validation failed: missing X-CSRF-Token header for {Method} {Path}",
                method,
                path
            );
            await WriteForbiddenAsync(
                context,
                "CSRF_TOKEN_MISSING",
                "CSRF token header is required for this request."
            );
            return;
        }

        var sessionJti =
            context.User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value
            ?? context.User.FindFirst("jti")?.Value
            ?? string.Empty;

        if (!ValidateHmacToken(headerToken, sessionJti))
        {
            _logger.LogWarning(
                "CSRF HMAC validation failed: invalid token for {Method} {Path}",
                method,
                path
            );
            await WriteForbiddenAsync(
                context,
                "CSRF_TOKEN_INVALID",
                "CSRF token is invalid or has expired. Please refresh the page."
            );
            return;
        }

        await _next(context);
    }

    private Task<bool> IsOriginTrustedAsync(HttpContext context, string origin) =>
        API.Security.CorsOriginValidator.IsOriginOrVerifiedDomainAllowedAsync(
            origin,
            _options.TrustedOrigins,
            _options.AllowDevelopmentLocalhostOrigins,
            context.RequestServices,
            context.RequestAborted
        );

    private static bool IsSameRequestAuthority(HttpContext context, string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin) || !context.Request.Host.HasValue)
            return false;

        var requestOrigin = $"{context.Request.Scheme}://{context.Request.Host.Value}";
        return string.Equals(
            origin.TrimEnd('/'),
            requestOrigin.TrimEnd('/'),
            StringComparison.OrdinalIgnoreCase
        );
    }

    private static bool IsCookieConsumingRequest(HttpContext context, string path)
    {
        if (
            context.Items.TryGetValue(
                CookieAuthMiddleware.CookieConsumedContextKey,
                out var consumed
            )
            && consumed is true
        )
        {
            return true;
        }

        var isCookieEndpoint =
            path.EndsWith("/refresh", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/logout", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/stop-impersonation", StringComparison.OrdinalIgnoreCase);

        if (!isCookieEndpoint || context.Request.Cookies.Count == 0)
            return false;

        foreach (var cookie in context.Request.Cookies)
        {
            if (
                (
                    cookie.Key.EndsWith("_refresh_token", StringComparison.OrdinalIgnoreCase)
                    || cookie.Key.EndsWith(".oidc.session", StringComparison.OrdinalIgnoreCase)
                )
                && !string.IsNullOrEmpty(cookie.Value)
            )
            {
                return true;
            }
        }

        return false;
    }
}
