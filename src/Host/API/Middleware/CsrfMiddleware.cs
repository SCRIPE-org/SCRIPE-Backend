using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using API.Extensions;
using Microsoft.Extensions.Options;

namespace API.Middleware;

// ═══════════════════════════════════════════════════════════════════════════════
// CSRF Protection — OWASP Enterprise-Grade Implementation
//
// Defense layers (in order of execution):
//
//   Layer 1 — Sec-Fetch-Metadata + Origin validation (cross-origin SPA aware)
//              Uses Sec-Fetch-Site + Sec-Fetch-Mode together (per OWASP Fetch Metadata
//              recommendation). For cross-origin SPA architectures where frontend and
//              backend are on different domains:
//                - cross-site + cors mode → ALLOWED (browser did CORS preflight)
//                - cross-site + navigate mode → BLOCKED (form-based CSRF attack)
//              Origin header is validated against the CORS whitelist as defense-in-depth.
//              Reference: https://web.dev/articles/fetch-metadata
//              Reference: https://w3c.github.io/webappsec-fetch-metadata/
//
//   Layer 2 — Bearer token bypass
//              Bearer tokens (Authorization: Bearer <JWT>) are stored in JS memory
//              and manually attached to requests. An attacker's page cannot read or
//              attach them cross-origin. This makes Bearer-authenticated requests
//              inherently CSRF-proof.
//              Reference: OWASP CSRF Cheat Sheet — "Employing Custom Request Headers"
//
//   Layer 3 — HMAC-SHA256 Signed Double-Submit Cookie (OWASP RECOMMENDED)
//              Token = HMAC-SHA256(secret, jti + "!" + nonce) + "." + nonce
//              Bound to the specific JWT session via the `jti` claim.
//              Attacker cannot forge without server HMAC secret AND session's jti.
//              Reference: OWASP CSRF Cheat Sheet — "Signed Double-Submit Cookie"
//
//   Layer 4 — __Host- cookie prefix
//              Browser-enforced: Secure=true, Path=/, no Domain attribute.
//              Prevents subdomain cookie injection attacks.
//              Reference: RFC 6265bis — Cookie Prefixes
//
// Token Delivery for Cross-Origin SPAs:
//   Since frontend (admin.scripe.org) cannot read backend (onrender.com) cookies
//   via document.cookie, the signed CSRF token is ALSO returned in the
//   X-CSRF-Token response header on every request. The frontend stores this
//   in memory and echoes it back as the X-CSRF-Token request header.
//
// OWASP References:
//   https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html
//   OWASP ASVS 4.0 §4.2.2
// ═══════════════════════════════════════════════════════════════════════════════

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
    ];

    /// <summary>
    /// The __Host- cookie name (production) enforces Secure, Path=/, no Domain.
    /// Always use __Host- prefix — OWASP standard.
    /// </summary>
    public string CookieName => "__Host-XSRF-TOKEN";
}

/// <summary>
/// Configuration section options for binding from appsettings.json.
/// </summary>
public class CsrfConfiguration
{
    public const string SectionName = "Csrf";
    public string Secret { get; set; } = string.Empty;
}

/// <summary>
/// Enterprise-grade CSRF Protection Middleware.
///
/// Implements OWASP Signed Double-Submit Cookie pattern with four defense layers:
/// Sec-Fetch-Metadata + Origin validation → Bearer bypass → HMAC token validation → __Host- cookie prefix.
///
/// Cross-Origin SPA Architecture Support:
///   When the frontend (e.g., admin.scripe.org) and backend (e.g., scripe-backend.onrender.com)
///   are on different origins, Sec-Fetch-Site will ALWAYS be "cross-site". This is correct
///   browser behavior. Layer 1 handles this by checking Sec-Fetch-Mode alongside Sec-Fetch-Site:
///     - cross-site + cors → the browser performed a CORS preflight check → ALLOWED
///     - cross-site + navigate → form submission from another site → BLOCKED (actual CSRF)
///   Additionally, the Origin header is validated against Cors:AllowedOrigins.
///
/// Token lifecycle:
///   1. On each response, a new HMAC-signed CSRF token is issued and:
///      a) Set as the __Host-XSRF-TOKEN cookie (Secure, Path=/, no Domain)
///      b) Included in the X-CSRF-Token response header (for cross-origin SPAs)
///   2. On state-changing mutations (POST/PUT/PATCH/DELETE), the middleware:
///      a) Validates Sec-Fetch-Metadata + Origin — blocks navigate-mode cross-site requests
///      b) Skips further checks for Bearer-authenticated requests
///      c) Validates X-CSRF-Token header against a fresh HMAC computed server-side
/// </summary>
public sealed class CsrfMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CsrfMiddleware> _logger;
    private readonly CsrfOptions _options;
    private readonly byte[] _hmacKeyBytes;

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

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? string.Empty;

        // ── Issue a fresh signed CSRF token on every response ───────────────
        // This regenerates the token eagerly, ensuring it's always current.
        // The token is delivered via both cookie and response header.
        IssueSignedCsrfToken(context);

        // ── Layer 0: Skip safe methods ──────────────────────────────────────
        if (
            HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
        )
        {
            await _next(context);
            return;
        }

        // ── Layer 0: Skip excluded paths ────────────────────────────────────
        foreach (var prefix in _options.ExcludedPathPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                await _next(context);
                return;
            }
        }

        // ── Layer 1: Sec-Fetch-Metadata + Origin validation ─────────────────
        // OWASP Fetch Metadata defense-in-depth for modern browsers (~98% coverage).
        //
        // For CROSS-ORIGIN SPA architectures (frontend and backend on different domains):
        //   Sec-Fetch-Site will ALWAYS be "cross-site" — this is correct browser behavior.
        //   We use Sec-Fetch-Mode to distinguish legitimate API calls from CSRF attacks:
        //
        //   | Sec-Fetch-Site | Sec-Fetch-Mode | Scenario                        | Action  |
        //   |----------------|----------------|---------------------------------|---------|
        //   | same-origin    | *              | Same-origin request             | ALLOW   |
        //   | same-site      | *              | Same-site (subdomain) request   | ALLOW   |
        //   | none           | *              | Direct navigation / bookmark    | ALLOW   |
        //   | cross-site     | cors           | JS fetch() with CORS preflight  | ALLOW * |
        //   | cross-site     | navigate       | Form submission from other site | BLOCK   |
        //   | cross-site     | no-cors        | Simple request without preflight| BLOCK   |
        //   | cross-site     | websocket      | WebSocket from other site       | BLOCK   |
        //
        //   * cross-site + cors is allowed ONLY when the Origin header matches our
        //     Cors:AllowedOrigins whitelist. The browser already enforced CORS preflight,
        //     and we double-check Origin server-side.
        //
        // Reference: https://web.dev/articles/fetch-metadata
        // Reference: OWASP — "Using Fetch Metadata" defense
        var secFetchSite = context.Request.Headers["Sec-Fetch-Site"].FirstOrDefault();
        if (!string.IsNullOrEmpty(secFetchSite))
        {
            if (string.Equals(secFetchSite, "cross-site", StringComparison.OrdinalIgnoreCase))
            {
                var secFetchMode = context.Request.Headers["Sec-Fetch-Mode"].FirstOrDefault();

                // cross-site + cors = JavaScript fetch() that went through CORS preflight.
                // The browser already validated the origin against our CORS policy.
                // We additionally verify the Origin header against our whitelist.
                if (string.Equals(secFetchMode, "cors", StringComparison.OrdinalIgnoreCase))
                {
                    var origin = context.Request.Headers.Origin.FirstOrDefault();

                    if (!string.IsNullOrEmpty(origin) && IsOriginTrusted(origin))
                    {
                        // Trusted origin + CORS mode → legitimate cross-origin SPA request.
                        // Fall through to Layer 2/3 for additional validation.
                        _logger.LogDebug(
                            "CSRF Layer 1: Allowed cross-site CORS request from trusted origin {Origin} for {Method} {Path}",
                            origin,
                            method,
                            path
                        );
                    }
                    else
                    {
                        // cross-site + cors but from an UNTRUSTED origin.
                        // CORS policy would block this anyway, but we fail early with a clear message.
                        _logger.LogWarning(
                            "CSRF blocked: cross-site CORS request from untrusted origin {Origin} for {Method} {Path}",
                            context.Request.Headers.Origin.FirstOrDefault() ?? "(none)",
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
                else
                {
                    // cross-site + navigate/no-cors/websocket = potential CSRF attack.
                    // - navigate: HTML form submission from another site (classic CSRF vector)
                    // - no-cors: Simple request that bypasses CORS preflight (<img>, <form>)
                    // - websocket: WebSocket connection from another site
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
            }
            // same-origin, same-site, none → allowed (fall through to next layers)
        }
        // If Sec-Fetch-Site is absent → legacy browser or direct API call (e.g., Postman, curl).
        // Fall through to Layer 2/3 for authentication-based validation.

        // ── Layer 2: Bearer token bypass ────────────────────────────────────
        // Requests with Authorization: Bearer <JWT> are inherently CSRF-proof.
        // The browser stores JWT in JavaScript memory (not cookies), so a CSRF
        // attacker's page cannot read or attach it to cross-origin requests.
        // Reference: OWASP CSRF Cheat Sheet — "Employing Custom Request Headers"
        var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
        if (
            !string.IsNullOrEmpty(authHeader)
            && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        )
        {
            await _next(context);
            return;
        }

        // Programmatic X-API-Key clients attach a custom request header (not ambient browser cookies).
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

        // ── Layer 2.5: Unauthenticated requests bypass ─────────────────────
        // If the request is not authenticated (no session cookie, no Bearer token),
        // there is no authenticated session for an attacker to exploit via CSRF.
        // Login endpoints are unauthenticated — they establish a session, not exploit one.
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        // ── Layer 3: HMAC Signed Double-Submit Cookie validation ─────────────
        // Only reached for cookie-authenticated requests without Bearer token.
        // Validates that the X-CSRF-Token header contains a valid HMAC token.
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

        // Extract the jti from the current authenticated user's JWT, if available.
        // If not authenticated, use a zero-session binding (still validates nonce format).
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

    // ── Origin Validation ───────────────────────────────────────────────────

    /// <summary>
    /// Checks if the given origin is trusted by the active CORS policy.
    /// Uses <see cref="API.Security.CorsOriginValidator"/> so lookalike/userinfo/scheme
    /// protections match CORS identically and Development supports <c>*.localhost:3000</c>.
    /// </summary>
    private bool IsOriginTrusted(string origin) =>
        _options.AllowDevelopmentLocalhostOrigins
            ? API.Security.CorsOriginValidator.IsDevelopmentOriginAllowed(
                origin,
                _options.TrustedOrigins
            )
            : API.Security.CorsOriginValidator.IsAllowed(origin, _options.TrustedOrigins);

    // ── Token Issuance ──────────────────────────────────────────────────────

    /// <summary>
    /// Issues a new signed CSRF token on every response:
    ///   1. Sets the __Host-XSRF-TOKEN cookie (Secure, Path=/, no Domain)
    ///   2. Sets the X-CSRF-Token response header (for cross-origin SPAs)
    ///
    /// The token contains a fresh nonce each call, so it rotates on every request.
    /// The frontend must capture it from the response header.
    /// </summary>
    private void IssueSignedCsrfToken(HttpContext context)
    {
        if (context.Response.HasStarted)
            return;

        // Extract jti from current JWT if authenticated
        var sessionJti =
            context.User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value
            ?? context.User.FindFirst("jti")?.Value
            ?? string.Empty;

        var (token, _) = GenerateHmacToken(sessionJti);

        // Set as __Host- cookie (Secure, Path=/, no Domain — browser-enforced)
        context.Response.Cookies.Append(
            _options.CookieName,
            token,
            new CookieOptions
            {
                HttpOnly = false, // Frontend JS must be able to read it (same-origin)
                Secure = true, // __Host- REQUIRES Secure=true
                SameSite = SameSiteMode.None, // Required for cross-origin with credentials
                Path = "/", // __Host- REQUIRES Path=/
                // Domain intentionally NOT set — __Host- prefix forbids it
                MaxAge = _options.CookieMaxAge,
            }
        );

        // Expose via response header for cross-origin SPAs that cannot read cookies
        // from a different domain via document.cookie
        context.Response.Headers["X-CSRF-Token"] = token;

        // Expose the header via CORS so the browser allows JS to read it
        // (Access-Control-Expose-Headers is set in CORS policy, but we add it here as backup)
        var existingExpose = context.Response.Headers.AccessControlExposeHeaders.ToString();
        if (!existingExpose.Contains("X-CSRF-Token", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers.AccessControlExposeHeaders = string.IsNullOrEmpty(
                existingExpose
            )
                ? "X-CSRF-Token"
                : $"{existingExpose}, X-CSRF-Token";
        }
    }

    // ── HMAC Token Generation ───────────────────────────────────────────────

    /// <summary>
    /// Generates an HMAC-SHA256 signed CSRF token.
    ///
    /// Format: {hmacHex}.{nonceHex}
    ///
    /// HMAC input: sessionJti + "!" + nonce
    /// - sessionJti: JWT `jti` claim — unique per token issuance, changes every login
    /// - nonce: 32 cryptographically random bytes — prevents replay and collision
    ///
    /// An attacker cannot forge this without:
    ///   a) The server HMAC secret (Csrf:Secret in appsettings), AND
    ///   b) The victim's current JWT jti value
    ///
    /// OWASP Reference: Signed Double-Submit Cookie — HMAC CSRF Tokens section
    /// </summary>
    private (string token, string nonce) GenerateHmacToken(string sessionJti)
    {
        var nonceBytes = RandomNumberGenerator.GetBytes(32);
        var nonceHex = Convert.ToHexString(nonceBytes).ToLowerInvariant();

        var message = $"{sessionJti.Length}!{sessionJti}!{nonceHex.Length}!{nonceHex}";
        var messageBytes = Encoding.UTF8.GetBytes(message);

        using var hmac = new HMACSHA256(_hmacKeyBytes);
        var hmacBytes = hmac.ComputeHash(messageBytes);
        var hmacHex = Convert.ToHexString(hmacBytes).ToLowerInvariant();

        return ($"{hmacHex}.{nonceHex}", nonceHex);
    }

    // ── HMAC Token Validation ───────────────────────────────────────────────

    /// <summary>
    /// Validates an HMAC-signed CSRF token against the current session.
    ///
    /// Steps:
    ///   1. Split token into hmacPart + noncePart
    ///   2. Recompute HMAC using current session jti + extracted nonce
    ///   3. Constant-time comparison to prevent timing attacks
    /// </summary>
    private bool ValidateHmacToken(string token, string sessionJti)
    {
        try
        {
            var dotIndex = token.IndexOf('.');
            if (dotIndex < 1 || dotIndex >= token.Length - 1)
                return false;

            var hmacPartFromRequest = token[..dotIndex];
            var nonceFromRequest = token[(dotIndex + 1)..];

            // Reject obviously malformed tokens
            if (hmacPartFromRequest.Length != 64 || nonceFromRequest.Length != 64)
                return false;

            // Recompute expected HMAC using server secret + session jti + nonce from request
            var message =
                $"{sessionJti.Length}!{sessionJti}!{nonceFromRequest.Length}!{nonceFromRequest}";
            var messageBytes = Encoding.UTF8.GetBytes(message);

            using var hmac = new HMACSHA256(_hmacKeyBytes);
            var expectedHmacBytes = hmac.ComputeHash(messageBytes);
            var expectedHmacHex = Convert.ToHexString(expectedHmacBytes).ToLowerInvariant();

            // Constant-time comparison — prevents timing attacks
            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(hmacPartFromRequest),
                Encoding.ASCII.GetBytes(expectedHmacHex)
            );
        }
        catch
        {
            return false;
        }
    }

    // ── Response Helpers ────────────────────────────────────────────────────

    private static async Task WriteForbiddenAsync(
        HttpContext context,
        string errorCode,
        string message
    )
    {
        if (context.Response.HasStarted)
            return;
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(
            $$$"""{"statusCode":403,"errorCode":"{{{errorCode}}}","message":"{{{message}}}"}"""
        );
    }
}

/// <summary>
/// Extension methods for CSRF middleware registration.
/// </summary>
public static class CsrfMiddlewareExtensions
{
    /// <summary>
    /// S0.15: Registers enterprise-grade CSRF protection middleware.
    /// Implements OWASP Signed Double-Submit Cookie + Sec-Fetch-Metadata + Origin validation + __Host- prefix.
    ///
    /// Must be placed AFTER UseAuthentication and BEFORE UseAuthorization.
    /// Requires 'Csrf:Secret' configuration key (min 32 chars, cryptographically random).
    /// Reads 'Cors:AllowedOrigins' to build the trusted origins whitelist for Layer 1.
    /// </summary>
    public static IApplicationBuilder UseCsrfProtection(
        this IApplicationBuilder app,
        Action<CsrfOptions>? configure = null
    )
    {
        // Resolve configuration from DI
        var config = app.ApplicationServices.GetRequiredService<IConfiguration>();

        // Resolve HMAC secret
        var csrfConfig =
            config.GetSection(CsrfConfiguration.SectionName).Get<CsrfConfiguration>()
            ?? new CsrfConfiguration();

        // Resolve trusted origins from CORS configuration (Cors:AllowedOrigins)
        var corsSettings = config.GetSection("Cors").Get<CorsSettings>();
        var trustedOrigins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (corsSettings?.AllowedOrigins?.Length > 0)
        {
            foreach (var origin in corsSettings.AllowedOrigins)
            {
                if (!string.IsNullOrWhiteSpace(origin))
                    trustedOrigins.Add(origin);
            }
        }

        var env = app.ApplicationServices.GetService<IWebHostEnvironment>();
        var options = new CsrfOptions
        {
            HmacSecret = csrfConfig.Secret,
            TrustedOrigins = trustedOrigins,
            AllowDevelopmentLocalhostOrigins =
                env is not null && (env.IsDevelopment() || env.IsEnvironment("Testing")),
        };

        configure?.Invoke(options);

        var logger = app
            .ApplicationServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("CsrfMiddleware");
        logger.LogInformation(
            "CSRF middleware initialized with {Count} trusted origins: {Origins}",
            trustedOrigins.Count,
            string.Join(", ", trustedOrigins)
        );

        return app.UseMiddleware<CsrfMiddleware>(options);
    }
}
