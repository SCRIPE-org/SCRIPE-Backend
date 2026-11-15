using System.Security.Claims;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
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
public sealed partial class OidcServerController : ControllerBase
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _protector;
    private readonly ILogger<OidcServerController> _logger;
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of <see cref="OidcServerController"/>.
    /// </summary>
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

        // Step 1: Authenticate via OidcSession COOKIE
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

        // Step 2: User IS authenticated — look up the OAuth app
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

        // Step 3: Consent Check and CSRF Protection
        bool requireConsent = oauthApp.RequireConsent;

        if (HttpMethods.IsGet(Request.Method))
        {
            if (requireConsent)
            {
                // CSRF PROTECTION: Generate a secure consent_ticket
                var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var ticketData = $"{userId}|{clientId}|{request.Scope}|{timestamp}";
                var consentTicket = _protector.Protect(ticketData);

                var frontendUrl =
                    _configuration["OpenIddict:FrontendBaseUrl"] ?? "http://localhost:3000";
                var oidcQueryString = BuildOidcQueryString(request);
                var displayName = oauthApp.DisplayName ?? clientId;

                var consentUrl =
                    $"{frontendUrl}/authorize?{oidcQueryString}&display_name={Uri.EscapeDataString(displayName ?? "")}&consent_ticket={Uri.EscapeDataString(consentTicket)}";

                return Redirect(consentUrl);
            }
        }
        else if (HttpMethods.IsPost(Request.Method) && requireConsent)
        {
            if (!ValidateConsentTicket(Request.Form["consent_ticket"].ToString(), userId, clientId, request.Scope))
            {
                return Forbid("OidcSession");
            }
        }

        // Step 4: Build OIDC principal + issue auth code
        var oidcPrincipal = await BuildOidcPrincipalAsync(principal, request);

        if (oauthApp.AccessTokenLifetimeMinutes > 0)
            oidcPrincipal.SetAccessTokenLifetime(
                TimeSpan.FromMinutes(oauthApp.AccessTokenLifetimeMinutes)
            );
        if (oauthApp.RefreshTokenLifetimeDays > 0)
            oidcPrincipal.SetRefreshTokenLifetime(
                TimeSpan.FromDays(oauthApp.RefreshTokenLifetimeDays)
            );

        return SignIn(oidcPrincipal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }
}
