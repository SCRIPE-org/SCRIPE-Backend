using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace API.Middleware;

// ═══════════════════════════════════════════════════════════════════════════════
// CSRF Protection — OWASP Enterprise-Grade Implementation
//
// Defense layers (in order of execution):
//
//   Layer 1 — Sec-Fetch-Site header (modern browser enforcement, ~98% coverage)
//              Blocks cross-site state-changing requests at the browser metadata level.
//              Cannot be forged by JavaScript from another origin.
//              Reference: https://w3c.github.io/webappsec-fetch-metadata/
//
//   Layer 2 — Bearer token bypass
//              Bearer tokens (Authorization: Bearer <JWT>) cannot be attached to
//              cross-origin requests by the browser, making CSRF impossible.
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
//   Since frontend (app.scripe.org) cannot read backend (onrender.com) cookies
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
    /// Path prefixes to skip CSRF validation entirely.
    /// These paths use their own CSRF mechanisms (OIDC state param, SAML RelayState, etc.)
    /// or are server-to-server calls that cannot include CSRF headers.
    /// </summary>
    public string[] ExcludedPathPrefixes { get; set; } =
    [
        "/hubs/",           // SignalR — uses connection negotiation
        "/api/v1/oidc/",    // OIDC — uses `state` parameter for CSRF
        "/api/v1/saml/",    // SAML — uses RelayState for CSRF
        "/.well-known/",    // OpenID discovery (GET-only, excluded for safety)
        "/connect/",        // OpenIddict — uses consent_ticket for CSRF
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
/// Sec-Fetch-Site validation → Bearer bypass → HMAC token validation → __Host- cookie prefix.
///
/// Token lifecycle:
///   1. On each response, a new HMAC-signed CSRF token is issued and:
///      a) Set as the __Host-XSRF-TOKEN cookie (Secure, Path=/, no Domain)
///      b) Included in the X-CSRF-Token response header (for cross-origin SPAs)
///   2. On state-changing mutations (POST/PUT/PATCH/DELETE), the middleware:
///      a) First checks Sec-Fetch-Site — rejects cross-site requests
///      b) Skips validation for Bearer-authenticated requests
///      c) Validates X-CSRF-Token header against a fresh HMAC computed server-side
/// </summary>
public sealed class CsrfMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CsrfMiddleware> _logger;
    private readonly CsrfOptions _options;
    private readonly byte[] _hmacKeyBytes;

    public CsrfMiddleware(
        RequestDelegate next,
        ILogger<CsrfMiddleware> logger,
        CsrfOptions options
    )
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
        if (HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method))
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

        // ── Layer 1: Sec-Fetch-Site (modern browser enforcement) ────────────
        // Browsers that support Fetch Metadata (Chrome 76+, Firefox 90+, Safari 16.4+,
        // Edge 79+ — ~98% global coverage as of 2025) send this header automatically.
        // It cannot be forged by JavaScript from another origin.
        var secFetchSite = context.Request.Headers["Sec-Fetch-Site"].FirstOrDefault();
        if (!string.IsNullOrEmpty(secFetchSite))
        {
            if (string.Equals(secFetchSite, "cross-site", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "CSRF blocked by Sec-Fetch-Site: cross-site for {Method} {Path}",
                    method, path
                );
                await WriteForbiddenAsync(context, "CSRF_SEC_FETCH_BLOCKED",
                    "Cross-site requests are not allowed.");
                return;
            }
            // same-origin, same-site, none → allowed (fall through to next layers)
        }
        // If Sec-Fetch-Site is absent → legacy browser or direct API call.
        // Fall through to the HMAC token validation (Layer 3).

        // ── Layer 2: Bearer token bypass ────────────────────────────────────
        // Requests with Authorization: Bearer <JWT> are inherently CSRF-proof.
        // The browser cannot attach this header to cross-origin requests.
        // Reference: OWASP CSRF Cheat Sheet — "Employing Custom Request Headers"
        var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
        if (!string.IsNullOrEmpty(authHeader)
            && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // ── Layer 2.5: Unauthenticated requests bypass ─────────────────────
        // If the request is not authenticated, there is no session to exploit.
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
                method, path
            );
            await WriteForbiddenAsync(context, "CSRF_TOKEN_MISSING",
                "CSRF token header is required for this request.");
            return;
        }

        // Extract the jti from the current authenticated user's JWT, if available.
        // If not authenticated, use a zero-session binding (still validates nonce format).
        var sessionJti = context.User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value
                      ?? context.User.FindFirst("jti")?.Value
                      ?? string.Empty;

        if (!ValidateHmacToken(headerToken, sessionJti))
        {
            _logger.LogWarning(
                "CSRF HMAC validation failed: invalid token for {Method} {Path}",
                method, path
            );
            await WriteForbiddenAsync(context, "CSRF_TOKEN_INVALID",
                "CSRF token is invalid or has expired. Please refresh the page.");
            return;
        }

        await _next(context);
    }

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
        if (context.Response.HasStarted) return;

        // Extract jti from current JWT if authenticated
        var sessionJti = context.User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value
                      ?? context.User.FindFirst("jti")?.Value
                      ?? string.Empty;

        var (token, _) = GenerateHmacToken(sessionJti);

        // Set as __Host- cookie (Secure, Path=/, no Domain — browser-enforced)
        context.Response.Cookies.Append(
            _options.CookieName,
            token,
            new CookieOptions
            {
                HttpOnly = false,       // Frontend JS must be able to read it (same-origin)
                Secure = true,          // __Host- REQUIRES Secure=true
                SameSite = SameSiteMode.None, // Required for cross-origin with credentials
                Path = "/",             // __Host- REQUIRES Path=/
                // Domain intentionally NOT set — __Host- prefix forbids it
                MaxAge = _options.CookieMaxAge,
            }
        );

        // Expose via response header for cross-origin SPAs that cannot read cookies
        // from a different domain via document.cookie
        context.Response.Headers["X-CSRF-Token"] = token;

        // Expose the header via CORS so the browser allows JS to read it
        // (Access-Control-Expose-Headers is set in CORS policy, but we add it here as backup)
        var existingExpose = context.Response.Headers["Access-Control-Expose-Headers"].ToString();
        if (!existingExpose.Contains("X-CSRF-Token", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers["Access-Control-Expose-Headers"] =
                string.IsNullOrEmpty(existingExpose)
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
            var message = $"{sessionJti.Length}!{sessionJti}!{nonceFromRequest.Length}!{nonceFromRequest}";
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

    private static async Task WriteForbiddenAsync(HttpContext context, string errorCode, string message)
    {
        if (context.Response.HasStarted) return;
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
    /// Implements OWASP Signed Double-Submit Cookie + Sec-Fetch-Site + __Host- prefix.
    ///
    /// Must be placed AFTER UseAuthentication and BEFORE UseAuthorization.
    /// Requires 'Csrf:Secret' configuration key (min 32 chars, cryptographically random).
    /// </summary>
    public static IApplicationBuilder UseCsrfProtection(
        this IApplicationBuilder app,
        Action<CsrfOptions>? configure = null
    )
    {
        // Resolve HMAC secret from DI configuration
        var config = app.ApplicationServices.GetRequiredService<IConfiguration>();
        var csrfConfig = config.GetSection(CsrfConfiguration.SectionName).Get<CsrfConfiguration>()
                         ?? new CsrfConfiguration();

        var options = new CsrfOptions
        {
            HmacSecret = csrfConfig.Secret,
        };

        configure?.Invoke(options);

        return app.UseMiddleware<CsrfMiddleware>(options);
    }
}
