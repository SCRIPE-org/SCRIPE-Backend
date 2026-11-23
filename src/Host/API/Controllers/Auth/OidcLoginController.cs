using System.Security.Claims;
using API.Security;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Options;
using global::Identity.Application.Queries.GetOidcIdentity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace API.Controllers;

/// <summary>
/// OIDC Login Bridge Controller
///
/// Bridges the SPA's JWT-based authentication with OpenIddict's cookie-based
/// authorization flow — exactly how Google and Keycloak work.
///
/// Flow:
/// 1. /connect/authorize detects user not authenticated (no OidcSession cookie)
/// 2. ASP.NET Cookie auth challenges → 302 to /oidc/login?ReturnUrl=...
/// 3. This controller checks the {cookiePrefix}_refresh_token httpOnly cookie
/// 4. If valid → creates OidcSession cookie → 302 back to /connect/authorize
/// 5. If no refresh cookie → 302 to SPA /login with returnUrl chain
/// 6. After SPA login (which sets the refresh cookie), browser returns here
/// 7. Refresh cookie exists → creates OidcSession → back to /connect/authorize
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]
public sealed class OidcLoginController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IConfiguration _configuration;
    private readonly IOptions<BrandingSettings>? _brandingOptions;
    private readonly ITenantUrlResolver? _tenantUrlResolver;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;
    private readonly IOptions<TenancySettings>? _tenancyOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="OidcLoginController"/>.
    /// </summary>
    public OidcLoginController(
        ISender mediator,
        IConfiguration configuration,
        IOptions<BrandingSettings>? brandingOptions = null,
        ITenantUrlResolver? tenantUrlResolver = null,
        IOptions<CentralFederationOptions>? federationOptions = null,
        IOptions<TenancySettings>? tenancyOptions = null
    )
    {
        _mediator = mediator;
        _configuration = configuration;
        _brandingOptions = brandingOptions;
        _tenantUrlResolver = tenantUrlResolver;
        _federationOptions = federationOptions;
        _tenancyOptions = tenancyOptions;
    }

    /// <summary>
    /// OIDC Login Bridge — called by OidcSession cookie Challenge().
    /// Checks the existing {cookiePrefix}_refresh_token cookie to authenticate the user
    /// without requiring a second login (seamless SSO).
    /// </summary>
    [HttpGet("~/oidc/login")]
    public async Task<IActionResult> Login([FromQuery] string? returnUrl)
    {
        var frontendUrl = OidcInteractiveUrlResolver.ResolveInteractiveFrontendBaseUrl(
            _configuration,
            _tenantUrlResolver,
            _federationOptions,
            _tenancyOptions
        );

        // Step 1: Check for existing refresh token cookie
        // (set by the SPA's CookieAuthMiddleware when user logged in)
        var cookieName = _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
        var refreshTokenValue = Request.Cookies[cookieName];

        if (!string.IsNullOrEmpty(refreshTokenValue))
        {
            // Execute CQRS Query to validate token and fetch claims
            var result = await _mediator.Send(
                new GetOidcIdentityQuery(refreshTokenValue),
                HttpContext.RequestAborted
            );

            if (result.IsSuccess && result.Value != null)
            {
                var identityData = result.Value;

                // ─── Step 2: Build Claims Identity ───
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, identityData.Id.ToString()),
                    new Claim(ClaimTypes.Name, identityData.Username),
                    new Claim("admin", identityData.IsAdmin ? "true" : "false"),
                };

                if (identityData.TenantId.HasValue)
                {
                    claims.Add(new Claim("tenantId", identityData.TenantId.Value.ToString()));
                }

                // ─── Step 3: Sign in with OidcSession cookie ───
                var identity = new ClaimsIdentity(claims, "OidcSession");
                var principal = new ClaimsPrincipal(identity);

                await HttpContext.SignInAsync(
                    "OidcSession",
                    principal,
                    new AuthenticationProperties
                    {
                        IsPersistent = false, // Ephemeral session cookie
                        ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(30),
                    }
                );

                // ─── Step 4: Redirect back to /connect/authorize ───
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }
                return Redirect("/");
            }
        }

        // ─── Step 5: No valid session → redirect to SPA login page ───
        // The returnUrl chain:
        //   SPA /login?redirect=http://backend/oidc/login?returnUrl=/connect/authorize?...
        // After SPA login:
        //   SPA → window.location.href = redirectUrl (jumps to backend)
        //   /oidc/login → creates OidcSession cookie → /connect/authorize?... (success)

        var backendHost = $"{Request.Scheme}://{Request.Host}";
        var safeReturnUrl =
            !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "/";
        var oidcLoginCallback =
            $"{backendHost}/oidc/login?returnUrl={Uri.EscapeDataString(safeReturnUrl)}";
        var spaLoginUrl = $"{frontendUrl}/login?redirect={Uri.EscapeDataString(oidcLoginCallback)}";

        return Redirect(spaLoginUrl);
    }

    /// <summary>
    /// Sign out the OIDC session (used by "Switch Account" on consent page).
    /// </summary>
    [HttpGet("~/oidc/logout")]
    public async Task<IActionResult> Logout([FromQuery] string? returnUrl)
    {
        await HttpContext.SignOutAsync("OidcSession");

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }
        return Redirect("/");
    }
}
