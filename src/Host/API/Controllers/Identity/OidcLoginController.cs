using System.Security.Claims;
using Core.Infrastructure.Architecture;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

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
/// 3. This controller checks the nexora_refresh_token httpOnly cookie
/// 4. If valid → creates OidcSession cookie → 302 back to /connect/authorize
/// 5. If no refresh cookie → 302 to SPA /login with returnUrl chain
/// 6. After SPA login (which sets the refresh cookie), browser returns here
/// 7. Refresh cookie exists → creates OidcSession → back to /connect/authorize
/// </summary>
[ApiController]
[BelongsToModule("Identity")]
public class OidcLoginController : ControllerBase
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly IConfiguration _configuration;

    public OidcLoginController(
        IRefreshTokenRepository refreshTokenRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        IConfiguration configuration
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _configuration = configuration;
    }

    /// <summary>
    /// OIDC Login Bridge — called by OidcSession cookie Challenge().
    /// Checks the existing nexora_refresh_token cookie to authenticate the user
    /// without requiring a second login (seamless SSO).
    /// </summary>
    [HttpGet("~/oidc/login")]
    public async Task<IActionResult> Login([FromQuery] string? returnUrl)
    {
        var frontendUrl = _configuration["OpenIddict:FrontendBaseUrl"] ?? "http://localhost:3000";

        // ─── Step 1: Check for existing refresh token cookie ───
        // (set by the SPA's CookieAuthMiddleware when user logged in)
        var refreshTokenValue = Request.Cookies["nexora_refresh_token"];

        if (!string.IsNullOrEmpty(refreshTokenValue))
        {
            // Look up the refresh token in the database
            var refreshToken = await _refreshTokenRepository.GetByTokenAsync(refreshTokenValue);

            if (refreshToken != null && refreshToken.IsActive)
            {
                // ─── Step 2: Build claims from the token's associated user ───
                var claims = new List<Claim>();

                if (refreshToken.AdminId.HasValue)
                {
                    var admin = await _adminRepository.GetByIdAsync(refreshToken.AdminId.Value);
                    if (admin != null && !admin.IsDeleted && admin.IsActive)
                    {
                        claims.Add(new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString()));
                        claims.Add(new Claim(ClaimTypes.Name, admin.Username));
                        claims.Add(new Claim("admin", "true"));
                        if (admin.TenantId.HasValue)
                            claims.Add(new Claim("tenantId", admin.TenantId.Value.ToString()));
                    }
                }
                else if (refreshToken.UserId.HasValue)
                {
                    var user = await _userRepository.GetByIdAsync(refreshToken.UserId.Value);
                    if (user != null && !user.IsDeleted && user.IsActive)
                    {
                        claims.Add(new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()));
                        claims.Add(new Claim(ClaimTypes.Name, user.Username));
                        claims.Add(new Claim("admin", "false"));
                        if (user.TenantId.HasValue)
                            claims.Add(new Claim("tenantId", user.TenantId.Value.ToString()));
                    }
                }

                if (claims.Count > 0)
                {
                    // ─── Step 3: Sign in with OidcSession cookie ───
                    var identity = new ClaimsIdentity(claims, "OidcSession");
                    var principal = new ClaimsPrincipal(identity);

                    await HttpContext.SignInAsync(
                        "OidcSession",
                        principal,
                        new AuthenticationProperties
                        {
                            IsPersistent = false,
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
        }

        // ─── Step 5: No valid session → redirect to SPA login page ───
        // The returnUrl chain:
        //   SPA /login?redirect=http://backend/oidc/login?returnUrl=/connect/authorize?...
        // After SPA login:
        //   SPA → window.location.href = redirectUrl (jumps to backend)
        //   /oidc/login → creates OidcSession cookie → /connect/authorize?... (success)

        var backendHost = $"{Request.Scheme}://{Request.Host}";
        var oidcLoginCallback =
            $"{backendHost}/oidc/login?returnUrl={Uri.EscapeDataString(returnUrl ?? "/")}";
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
