using System.Security.Claims;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Queries.GetOidcProfileClaims;
using global::Identity.Domain.Interfaces;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace API.Controllers;

/// <summary>
/// OIDC Server endpoints — OpenIddict passthrough controller.
///
/// Follows the official OpenIddict Velusia sample pattern exactly:
/// - Uses OidcSession COOKIE auth (like Google and Keycloak)
/// - Challenge() redirects to /oidc/login which bridges the SPA session
/// - Consent is checked via the custom IOAuthApplicationRepository
/// - Secure CSRF Consent Ticket pattern protects the POST endpoint
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]
public class OidcServerController : ControllerBase
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _protector;
    private readonly ILogger<OidcServerController> _logger;
    private readonly ISender _mediator;

    public OidcServerController(
        IOpenIddictApplicationManager applicationManager,
        IConfiguration configuration,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<OidcServerController> logger,
        ISender mediator
    )
    {
        _applicationManager = applicationManager;
        _configuration = configuration;
        // Create a dedicated protector for Consent CSRF tickets with a 15-minute expiration intent (handled manually)
        _protector = dataProtectionProvider.CreateProtector("OidcConsent.Ticket");
        _logger = logger;
        _mediator = mediator;
    }

    // ═══════════════════════════════════════════════════════════
    //  /connect/authorize — Authorization Endpoint
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Authorization endpoint — follows the official OpenIddict pattern.
    ///
    /// GET flow:
    ///   1. Check OidcSession cookie → if no cookie, Challenge() → /oidc/login
    ///   2. User authenticated → check consent requirement
    ///   3. If consent required → redirect to SPA consent page
    ///   4. If no consent needed → auto-approve → issue auth code
    ///
    /// POST flow (consent approval from SPA):
    ///   1. Check OidcSession cookie (still valid from GET step)
    ///   2. User authenticated → issue auth code → redirect to client app
    /// </summary>
    [HttpGet("~/connect/authorize")]
    [HttpPost("~/connect/authorize")]
    [IgnoreAntiforgeryToken] // We use our own custom cryptographically secure consent_ticket to prevent CSRF
    public async Task<IActionResult> Authorize()
    {
        var request =
            HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException(
                "The OpenID Connect request cannot be retrieved."
            );

        // ──────────────────────────────────────────────────────
        // Step 1: Authenticate via OidcSession COOKIE
        // ──────────────────────────────────────────────────────
        var result = await HttpContext.AuthenticateAsync("OidcSession");

        if (result is not { Succeeded: true })
        {
            var returnUrl =
                Request.PathBase
                + Request.Path
                + QueryString.Create(
                    Request.HasFormContentType
                        ? Request.Form.Select(x =>
                            KeyValuePair.Create<string, string?>(x.Key, x.Value.ToString())
                        )
                        : Request.Query.Select(x =>
                            KeyValuePair.Create<string, string?>(x.Key, x.Value.ToString())
                        )
                );

            return Redirect($"/oidc/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        }

        // ──────────────────────────────────────────────────────
        // Step 2: User IS authenticated — look up the OAuth app
        // ──────────────────────────────────────────────────────
        var principal = result.Principal!;
        var clientId = request.ClientId;
        var userId =
            principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("sub")?.Value
            ?? "";

        global::Identity.Domain.Entities.OAuthApplication? oauthApp = null;
        if (!string.IsNullOrWhiteSpace(clientId))
        {
            var userTenantId = Guid.TryParse(
                principal.FindFirst("tenantId")?.Value,
                out var parsedTenantId
            )
                ? parsedTenantId
                : (Guid?)null;

            var appResult = await _mediator.Send(
                new global::Identity.Application.Queries.OAuthApplication.GetOAuthApplicationByClientIdQuery(
                    clientId,
                    userTenantId
                )
            );

            // Missing metadata or a tenant mismatch must never turn consent off. The
            // custom Identity row is the source of tenant scope and consent policy.
            if (!appResult.IsSuccess || appResult.Value is null)
            {
                return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            }

            oauthApp = appResult.Value;

            if (oauthApp.TenantId.HasValue && oauthApp.TenantId != userTenantId)
            {
                return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            }
        }

        if (oauthApp is null)
        {
            return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        // ──────────────────────────────────────────────────────
        // Step 3: Consent Check and CSRF Protection
        // ──────────────────────────────────────────────────────
        bool requireConsent = oauthApp != null && oauthApp.RequireConsent;

        if (HttpMethods.IsGet(Request.Method))
        {
            if (requireConsent)
            {
                // ** CSRF PROTECTION: Generate a secure consent_ticket **
                // This replaces standard ASP.NET Core Anti-Forgery tokens (which don't work natively for decoupled SPAs).
                // It ensures that only the user who initiated the GET request can authorize the POST.
                var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var ticketData = $"{userId}|{clientId}|{request.Scope}|{timestamp}";
                var consentTicket = _protector.Protect(ticketData);

                // Redirect to SPA consent page
                var frontendUrl =
                    _configuration["OpenIddict:FrontendBaseUrl"] ?? "http://localhost:3000";
                var oidcQueryString = BuildOidcQueryString(request);
                var displayName = oauthApp?.DisplayName ?? clientId;

                var consentUrl =
                    $"{frontendUrl}/authorize?{oidcQueryString}&display_name={Uri.EscapeDataString(displayName ?? "")}&consent_ticket={Uri.EscapeDataString(consentTicket)}";

                return Redirect(consentUrl);
            }
        }
        else if (HttpMethods.IsPost(Request.Method))
        {
            if (requireConsent)
            {
                // ** CSRF VALIDATION **
                var submittedTicket = Request.Form["consent_ticket"].ToString();
                if (string.IsNullOrEmpty(submittedTicket))
                {
                    return Forbid("OidcSession"); // CSRF Attack or Missing Ticket
                }

                try
                {
                    var decrypted = _protector.Unprotect(submittedTicket);
                    var parts = decrypted.Split('|');

                    if (parts.Length != 4)
                        return Forbid("OidcSession");

                    var ticketUserId = parts[0];
                    var ticketClientId = parts[1];
                    var ticketScope = parts[2];
                    var ticketTimestamp = long.Parse(parts[3]);

                    // Verify the ticket belongs to the current user, client, and request scopes
                    if (
                        ticketUserId != userId
                        || ticketClientId != clientId
                        || ticketScope != request.Scope
                    )
                    {
                        return Forbid("OidcSession"); // Ticket tampered with or used for different user/app
                    }

                    // Ticket expires after 15 minutes to prevent replay attacks window
                    if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ticketTimestamp > 900)
                    {
                        return Forbid("OidcSession"); // Ticket expired
                    }
                }
                catch
                {
                    // Decryption failed -> Tampered ticket
                    return Forbid("OidcSession");
                }
            }
        }

        // ──────────────────────────────────────────────────────
        // Step 4: Build OIDC principal + issue auth code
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

    // ═══════════════════════════════════════════════════════════
    //  /connect/token — Token Endpoint
    // ═══════════════════════════════════════════════════════════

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

                    var ccPrincipal = new ClaimsPrincipal(identity);
                    ccPrincipal.SetScopes(request.GetScopes());

                    foreach (var claim in ccPrincipal.Claims)
                    {
                        claim.SetDestinations(
                            OpenIddictConstants.Destinations.AccessToken,
                            OpenIddictConstants.Destinations.IdentityToken
                        );
                    }

                    return SignIn(
                        ccPrincipal,
                        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
                    );
                }
            }
        }

        return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    // ═══════════════════════════════════════════════════════════
    //  Private: Build OIDC principal with full claims
    // ═══════════════════════════════════════════════════════════

    private async Task<ClaimsPrincipal> BuildOidcPrincipalAsync(
        ClaimsPrincipal sourcePrincipal,
        OpenIddictRequest request
    )
    {
        var claims = new List<Claim>();

        // Extract identity from the OidcSession cookie principal
        var userId =
            sourcePrincipal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? sourcePrincipal.FindFirst("sub")?.Value;
        var username =
            sourcePrincipal.FindFirst(ClaimTypes.Name)?.Value
            ?? sourcePrincipal.FindFirst("username")?.Value;
        var isAdmin = sourcePrincipal.FindFirst("admin")?.Value;
        var tenantId = sourcePrincipal.FindFirst("tenantId")?.Value;

        // Always add sub, name, and preferred_username
        if (userId != null)
            claims.Add(new Claim(OpenIddictConstants.Claims.Subject, userId));
        if (username != null)
        {
            claims.Add(new Claim(OpenIddictConstants.Claims.Name, username));
            claims.Add(new Claim(OpenIddictConstants.Claims.PreferredUsername, username));
        }

        // Add SCRIPE custom claims
        if (isAdmin != null)
            claims.Add(new Claim("admin", isAdmin));
        if (tenantId != null)
            claims.Add(new Claim("tenant_id", tenantId));

        // ─── Look up user or admin entity for rich profile/email claims ───
        var requestedScopes = request.GetScopes();

        if (userId != null && Guid.TryParse(userId, out var userGuid))
        {
            var profileResult = await _mediator.Send(
                new GetOidcProfileClaimsQuery(userGuid, isAdmin == "true", requestedScopes)
            );

            if (profileResult.IsSuccess && profileResult.Value != null)
            {
                var profile = profileResult.Value;

                // email scope → email claim
                if (
                    requestedScopes.Contains(OpenIddictConstants.Scopes.Email)
                    && !string.IsNullOrEmpty(profile.Email)
                )
                {
                    claims.Add(new Claim(OpenIddictConstants.Claims.Email, profile.Email));
                    claims.Add(
                        new Claim(
                            OpenIddictConstants.Claims.EmailVerified,
                            profile.IsEmailVerified.ToString().ToLower()
                        )
                    );
                }

                // profile scope → given_name, family_name, picture
                if (requestedScopes.Contains(OpenIddictConstants.Scopes.Profile))
                {
                    if (!string.IsNullOrEmpty(profile.FirstName))
                        claims.Add(
                            new Claim(OpenIddictConstants.Claims.GivenName, profile.FirstName)
                        );
                    if (!string.IsNullOrEmpty(profile.LastName))
                        claims.Add(
                            new Claim(OpenIddictConstants.Claims.FamilyName, profile.LastName)
                        );
                    if (!string.IsNullOrEmpty(profile.Picture))
                        claims.Add(new Claim(OpenIddictConstants.Claims.Picture, profile.Picture));
                    if (!string.IsNullOrEmpty(profile.PhoneNumber))
                        claims.Add(
                            new Claim(OpenIddictConstants.Claims.PhoneNumber, profile.PhoneNumber)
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
                    or OpenIddictConstants.Claims.PreferredUsername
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
        oidcPrincipal.SetScopes(request.GetScopes());

        return oidcPrincipal;
    }

    // ═══════════════════════════════════════════════════════════
    // Private: Reconstruct OIDC query string
    // ═══════════════════════════════════════════════════════════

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
