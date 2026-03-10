using System.Security.Claims;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace API.Controllers;

/// <summary>
/// OIDC Server endpoints — OpenIddict passthrough controller.
/// Handles /connect/authorize and /connect/token for third-party apps
/// authenticating against NEXORA as their identity provider.
///
/// Flow:
/// 1. GET  /connect/authorize → Check auth, check consent, redirect to SPA consent page
/// 2. POST /connect/authorize → User approved consent via SPA form POST, issue the code
/// 3. POST /connect/token     → Exchange auth code for access + ID tokens
/// </summary>
[ApiController]
[BelongsToModule("Identity")]
public class OidcServerController : ControllerBase
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IJwtService _jwtService;
    private readonly IUserRepository _userRepository;
    private readonly IOAuthApplicationRepository _oauthAppRepository;
    private readonly IConfiguration _configuration;

    public OidcServerController(
        IOpenIddictApplicationManager applicationManager,
        IJwtService jwtService,
        IUserRepository userRepository,
        IOAuthApplicationRepository oauthAppRepository,
        IConfiguration configuration
    )
    {
        _applicationManager = applicationManager;
        _jwtService = jwtService;
        _userRepository = userRepository;
        _oauthAppRepository = oauthAppRepository;
        _configuration = configuration;
    }

    /// <summary>
    /// Authorization endpoint.
    /// GET:  Checks auth + consent → redirects to SPA consent page if needed.
    /// POST: Receives consent approval from SPA (with JWT) → issues auth code.
    /// </summary>
    [HttpGet("~/connect/authorize")]
    [HttpPost("~/connect/authorize")]
    public async Task<IActionResult> Authorize()
    {
        var request =
            HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException(
                "The OpenID Connect request cannot be retrieved."
            );

        // ──────────────────────────────────────────────────────
        // Step 1: Authenticate the user
        // ──────────────────────────────────────────────────────
        AuthenticateResult? authResult = null;

        // 1a. Already authenticated (Bearer in header)
        if (User.Identity?.IsAuthenticated == true)
        {
            authResult = AuthenticateResult.Success(new AuthenticationTicket(User, "Bearer"));
        }
        // 1b. Form POST from SPA consent screen (JWT in form body)
        //     NOTE: We CANNOT use HttpContext.AuthenticateAsync() here because the JWT
        //     Bearer middleware already ran before this controller and cached a "no token"
        //     result. Setting Request.Headers.Authorization post-facto doesn't work.
        //     Instead, we validate the token directly via IJwtService.
        else if (HttpMethods.IsPost(Request.Method) && Request.HasFormContentType)
        {
            var accessToken = Request.Form["access_token"].FirstOrDefault();
            if (!string.IsNullOrEmpty(accessToken))
            {
                var (isValid, userId, username) = _jwtService.ValidateToken(accessToken);
                if (isValid && userId.HasValue)
                {
                    // Reconstruct the claims from the validated JWT
                    // We need to parse the JWT to extract admin/tenantId claims
                    var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
                    var jwt = handler.ReadJwtToken(accessToken);

                    var claims = new List<Claim>
                    {
                        new(ClaimTypes.NameIdentifier, userId.Value.ToString()),
                        new(ClaimTypes.Name, username ?? ""),
                    };

                    // Extract custom claims from the JWT payload
                    var adminClaim = jwt.Claims.FirstOrDefault(c => c.Type == "admin");
                    if (adminClaim != null)
                        claims.Add(new Claim("admin", adminClaim.Value));

                    var tenantClaim = jwt.Claims.FirstOrDefault(c => c.Type == "tenantId");
                    if (tenantClaim != null)
                        claims.Add(new Claim("tenantId", tenantClaim.Value));

                    var formPrincipal = new ClaimsPrincipal(new ClaimsIdentity(claims, "jwt-form"));
                    authResult = AuthenticateResult.Success(
                        new AuthenticationTicket(formPrincipal, "jwt-form")
                    );
                }
            }
        }

        // ──────────────────────────────────────────────────────
        // Step 2: Not authenticated → redirect to SPA login
        // ──────────────────────────────────────────────────────
        if (
            authResult?.Succeeded != true
            || authResult.Principal?.Identity?.IsAuthenticated != true
        )
        {
            var frontendUrl =
                _configuration["OpenIddict:FrontendBaseUrl"] ?? "http://localhost:3000";
            // Reconstruct query string from parsed OpenIddict request
            // (Request.QueryString may be empty after OpenIddict consumes it)
            var oidcQueryString = BuildOidcQueryString(request);
            var authorizeUrl = $"{frontendUrl}/authorize?{oidcQueryString}";
            return Redirect(authorizeUrl);
        }

        // ──────────────────────────────────────────────────────
        // Step 3: User IS authenticated — look up the OAuth app
        // ──────────────────────────────────────────────────────
        var principal = authResult.Principal;
        var clientId = request.ClientId;

        // Look up from our custom domain repository (has RequireConsent, lifetimes, etc.)
        Identity.Domain.Entities.OAuthApplication? oauthApp = null;
        if (!string.IsNullOrEmpty(clientId))
        {
            oauthApp = await _oauthAppRepository.GetByClientIdAsync(clientId);
        }

        // ──────────────────────────────────────────────────────
        // Step 4: Check if consent is required (GET only)
        // ──────────────────────────────────────────────────────
        if (oauthApp != null && oauthApp.RequireConsent && HttpMethods.IsGet(Request.Method))
        {
            // Redirect to SPA consent page so the user can click "Allow"
            var frontendUrl =
                _configuration["OpenIddict:FrontendBaseUrl"] ?? "http://localhost:3000";
            var oidcQueryString = BuildOidcQueryString(request);
            var displayName = oauthApp.DisplayName;
            var consentUrl =
                $"{frontendUrl}/authorize?{oidcQueryString}&display_name={Uri.EscapeDataString(displayName)}";
            return Redirect(consentUrl);
        }

        // ──────────────────────────────────────────────────────
        // Step 5: Build OIDC principal + issue auth code
        // ──────────────────────────────────────────────────────
        var oidcPrincipal = await BuildOidcPrincipalAsync(principal, request);

        // Apply per-app token lifetimes
        if (oauthApp != null)
        {
            if (oauthApp.AccessTokenLifetimeMinutes > 0)
                oidcPrincipal.SetAccessTokenLifetime(
                    TimeSpan.FromMinutes(oauthApp.AccessTokenLifetimeMinutes)
                );
            if (oauthApp.RefreshTokenLifetimeDays > 0)
                oidcPrincipal.SetRefreshTokenLifetime(
                    TimeSpan.FromDays(oauthApp.RefreshTokenLifetimeDays)
                );
        }

        return SignIn(oidcPrincipal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    /// <summary>
    /// Token endpoint — exchanges authorization codes for access + ID tokens.
    /// </summary>
    [HttpPost("~/connect/token")]
    public async Task<IActionResult> Exchange()
    {
        var request =
            HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException(
                "The OpenID Connect request cannot be retrieved."
            );

        // For authorization_code / refresh_token flows
        var result = await HttpContext.AuthenticateAsync(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );

        if (result.Succeeded && result.Principal != null)
        {
            return SignIn(
                result.Principal,
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            );
        }

        // For client_credentials grant
        if (request.IsClientCredentialsGrantType())
        {
            var clientId = request.ClientId;
            if (!string.IsNullOrEmpty(clientId))
            {
                var application = await _applicationManager.FindByClientIdAsync(clientId);
                if (application != null)
                {
                    var displayName = await _applicationManager.GetDisplayNameAsync(application);
                    var claims = new List<Claim>
                    {
                        new(OpenIddictConstants.Claims.Subject, clientId),
                        new(OpenIddictConstants.Claims.Name, displayName ?? "Service Account"),
                    };

                    var identity = new ClaimsIdentity(
                        claims,
                        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
                    );

                    var principal = new ClaimsPrincipal(identity);
                    principal.SetScopes(request.GetScopes());

                    foreach (var claim in principal.Claims)
                    {
                        claim.SetDestinations(
                            OpenIddictConstants.Destinations.AccessToken,
                            OpenIddictConstants.Destinations.IdentityToken
                        );
                    }

                    return SignIn(
                        principal,
                        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
                    );
                }
            }
        }

        return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    // ═══════════════════════════════════════════════
    // Private: Build OIDC principal with full claims
    // ═══════════════════════════════════════════════

    private async Task<ClaimsPrincipal> BuildOidcPrincipalAsync(
        ClaimsPrincipal sourcePrincipal,
        OpenIddictRequest request
    )
    {
        var claims = new List<Claim>();

        // Extract identity from the NEXORA JWT
        var userId =
            sourcePrincipal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? sourcePrincipal.FindFirst("sub")?.Value;
        var username =
            sourcePrincipal.FindFirst(ClaimTypes.Name)?.Value
            ?? sourcePrincipal.FindFirst("username")?.Value;
        var isAdmin = sourcePrincipal.FindFirst("admin")?.Value;
        var tenantId = sourcePrincipal.FindFirst("tenantId")?.Value;

        // Always add sub and name
        if (userId != null)
            claims.Add(new Claim(OpenIddictConstants.Claims.Subject, userId));
        if (username != null)
            claims.Add(new Claim(OpenIddictConstants.Claims.Name, username));

        // Add NEXORA custom claims
        if (isAdmin != null)
            claims.Add(new Claim("admin", isAdmin));
        if (tenantId != null)
            claims.Add(new Claim("tenant_id", tenantId));

        // ─── Look up user entity for rich profile/email claims ───
        var requestedScopes = request.GetScopes();

        if (userId != null && Guid.TryParse(userId, out var userGuid))
        {
            var user = await _userRepository.GetByIdAsync(userGuid);
            if (user != null)
            {
                // email scope → email claim
                if (
                    requestedScopes.Contains(OpenIddictConstants.Scopes.Email)
                    && !string.IsNullOrEmpty(user.Email)
                )
                {
                    claims.Add(new Claim(OpenIddictConstants.Claims.Email, user.Email));
                    claims.Add(
                        new Claim(
                            OpenIddictConstants.Claims.EmailVerified,
                            user.IsEmailVerified.ToString().ToLower()
                        )
                    );
                }

                // profile scope → given_name, family_name, picture
                if (requestedScopes.Contains(OpenIddictConstants.Scopes.Profile))
                {
                    if (!string.IsNullOrEmpty(user.FirstName))
                        claims.Add(new Claim(OpenIddictConstants.Claims.GivenName, user.FirstName));
                    if (!string.IsNullOrEmpty(user.LastName))
                        claims.Add(new Claim(OpenIddictConstants.Claims.FamilyName, user.LastName));
                    if (!string.IsNullOrEmpty(user.ImagePath))
                        claims.Add(new Claim(OpenIddictConstants.Claims.Picture, user.ImagePath));
                    if (!string.IsNullOrEmpty(user.PhoneNumber))
                        claims.Add(
                            new Claim(OpenIddictConstants.Claims.PhoneNumber, user.PhoneNumber)
                        );
                }

                // roles scope → role claim(s)
                if (requestedScopes.Contains(OpenIddictConstants.Scopes.Roles))
                {
                    var role = isAdmin == "true" ? "admin" : "user";
                    claims.Add(new Claim(OpenIddictConstants.Claims.Role, role));
                }
            }
        }

        // ─── Set claim destinations ─────────────────────────
        foreach (var claim in claims)
        {
            claim.SetDestinations(
                claim.Type switch
                {
                    // Identity claims → both access and ID tokens
                    OpenIddictConstants.Claims.Subject
                    or OpenIddictConstants.Claims.Name
                    or OpenIddictConstants.Claims.Email
                    or OpenIddictConstants.Claims.EmailVerified
                    or OpenIddictConstants.Claims.GivenName
                    or OpenIddictConstants.Claims.FamilyName
                    or OpenIddictConstants.Claims.Picture
                    or OpenIddictConstants.Claims.PhoneNumber
                    or OpenIddictConstants.Claims.Role =>
                    [
                        OpenIddictConstants.Destinations.AccessToken,
                        OpenIddictConstants.Destinations.IdentityToken,
                    ],

                    // Custom claims → both tokens
                    "admin" or "tenant_id" =>
                    [
                        OpenIddictConstants.Destinations.AccessToken,
                        OpenIddictConstants.Destinations.IdentityToken,
                    ],

                    // Everything else → access token only
                    _ => [OpenIddictConstants.Destinations.AccessToken],
                }
            );
        }

        var identity = new ClaimsIdentity(
            claims,
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );

        var oidcPrincipal = new ClaimsPrincipal(identity);

        // Set scopes
        oidcPrincipal.SetScopes(request.GetScopes());

        return oidcPrincipal;
    }

    // ═══════════════════════════════════════════════
    // Private: Reconstruct OIDC query string
    // ═══════════════════════════════════════════════

    /// <summary>
    /// Reconstructs the OIDC query string from the parsed OpenIddictRequest.
    /// We cannot rely on Request.QueryString because OpenIddict's passthrough
    /// middleware may consume/strip the original query parameters.
    /// </summary>
    private static string BuildOidcQueryString(OpenIddictRequest request)
    {
        var parts = new List<string>();

        void Add(string key, string? value)
        {
            if (!string.IsNullOrEmpty(value))
                parts.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
        }

        Add("client_id", request.ClientId);
        Add("redirect_uri", request.RedirectUri);
        Add("response_type", request.ResponseType);
        Add("scope", request.Scope);
        Add("state", request.State);
        Add("code_challenge", request.CodeChallenge);
        Add("code_challenge_method", request.CodeChallengeMethod);
        Add("nonce", request.Nonce);
        Add("response_mode", request.ResponseMode);
        Add("prompt", request.Prompt);
        Add("login_hint", request.LoginHint);

        return string.Join("&", parts);
    }
}
