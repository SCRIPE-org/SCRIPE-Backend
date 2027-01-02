using System.Security.Claims;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Options;
using global::Identity.Application.Queries.GetOidcIdentity;
using global::Identity.Application.Queries.GetOidcPermanentAuthorization;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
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
    private readonly string _refreshCookieName;
    private readonly ITenantUrlResolver? _tenantUrlResolver;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;
    private readonly IOptions<TenancySettings>? _tenancyOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="OidcServerController"/>.
    /// </summary>
    public OidcServerController(
        IOpenIddictApplicationManager applicationManager,
        IConfiguration configuration,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<OidcServerController> logger,
        ISender mediator,
        IOptions<BrandingSettings>? brandingOptions = null,
        ITenantUrlResolver? tenantUrlResolver = null,
        IOptions<CentralFederationOptions>? federationOptions = null,
        IOptions<TenancySettings>? tenancyOptions = null
    )
    {
        _applicationManager = applicationManager;
        _configuration = configuration;
        // Create a dedicated protector for Consent CSRF tickets with a 15-minute expiration intent (handled manually)
        _protector = dataProtectionProvider.CreateProtector("OidcConsent.Ticket");
        _logger = logger;
        _mediator = mediator;
        _refreshCookieName = brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
        _tenantUrlResolver = tenantUrlResolver;
        _federationOptions = federationOptions;
        _tenancyOptions = tenancyOptions;
    }

    // ═══════════════════════════════════════════════════════════
    //  /connect/authorize — Authorization Endpoint
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Authorization endpoint — follows the official OpenIddict pattern.
    ///
    /// GET flow:
    ///   1. Check OidcSession cookie → if no cookie, Challenge() → /oidc/login
    ///   2. User authenticated → check consent requirement and permanent authorization coverage
    ///   3. If consent required or scopes expanded → redirect to SPA consent page
    ///   4. If covered / approved → persist/reuse permanent authorization and issue auth code
    ///
    /// POST flow (consent approval from SPA):
    ///   1. Check OidcSession cookie (still valid from GET step)
    ///   2. Validate CSRF consent_ticket + check explicit deny
    ///   3. Persist/upgrade permanent authorization bound to tenantId + principalType → issue auth code
    /// </summary>
    [HttpGet("~/connect/authorize")]
    [HttpPost("~/connect/authorize")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken] // We use our own custom cryptographically secure consent_ticket to prevent CSRF
    public async Task<IActionResult> Authorize()
    {
        var request = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException(
                "The OpenID Connect request cannot be retrieved."
            );

        // Step 1: Authenticate via OidcSession COOKIE and bind to a live refresh-token session
        var result = await HttpContext.AuthenticateAsync("OidcSession");

        var sessionPrincipal = result.Principal;
        var sessionValid =
            result is { Succeeded: true }
            && sessionPrincipal is not null
            && await IsOidcSessionActiveAsync(sessionPrincipal, HttpContext.RequestAborted);

        if (!sessionValid)
        {
            return await RedirectToLoginForAuthorizeAsync(result);
        }

        // Step 2: User IS authenticated — look up the OAuth app
        var principal = sessionPrincipal!;
        var clientId = request.ClientId;
        var userId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("sub")?.Value
            ?? "";
        if (
            !Guid.TryParse(userId, out var userGuid)
            || userGuid == Guid.Empty
            || !AccountPrincipalTypes.TryReadSessionPrincipal(principal, out var isOperationalUser)
        )
        {
            return Forbid("OidcSession");
        }

        var principalFamily = isOperationalUser
            ? AccountPrincipalTypes.User
            : AccountPrincipalTypes.CustomerAccount;
        var userTenantId = Guid.TryParse(
            principal.FindFirst("tenantId")?.Value,
            out var parsedTenantId
        )
            ? parsedTenantId
            : (Guid?)null;

        if (!isOperationalUser && (!userTenantId.HasValue || userTenantId.Value == Guid.Empty))
        {
            return Forbid("OidcSession");
        }

        global::Identity.Domain.Entities.OAuthApplication? oauthApp = null;
        if (!string.IsNullOrWhiteSpace(clientId))
        {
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

            if (!oauthApp.IsActive || oauthApp.IsDeleted)
            {
                return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            }

            if (oauthApp.TenantId.HasValue && oauthApp.TenantId != userTenantId)
            {
                return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            }
        }

        if (oauthApp is null)
        {
            return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        // Step 3: Resolve existing permanent authorization status & enforce consent (no silent scope growth)
        var requestedScopes = request.GetScopes();
        var ct = HttpContext.RequestAborted;

        string? openIddictAppId = null;
        var hasExistingAuthorization = false;
        var existingCoversAllScopes = false;
        var hasPromptConsent = request.HasPromptValue("consent");

        if (!string.IsNullOrWhiteSpace(clientId))
        {
            var openIddictApp = await _applicationManager.FindByClientIdAsync(clientId, ct);
            if (openIddictApp is not null)
            {
                openIddictAppId = await _applicationManager.GetIdAsync(openIddictApp, ct);
            }

            if (!string.IsNullOrWhiteSpace(openIddictAppId))
            {
                var statusResult = await _mediator.Send(
                    new GetOidcPermanentAuthorizationQuery(
                        userGuid,
                        openIddictAppId,
                        principalFamily,
                        userTenantId,
                        requestedScopes
                    ),
                    ct
                );
                if (statusResult is { IsSuccess: true, Value: not null })
                {
                    hasExistingAuthorization = statusResult.Value.HasExistingAuthorization;
                    existingCoversAllScopes = statusResult.Value.CoversAllRequestedScopes;
                }
            }
        }

        // Force fresh explicit consent whenever scopes exceed an existing permanent authorization,
        // when prompt=consent is requested, or when RequireConsent is set without a covering grant.
        var scopesExpandedBeyondExisting = hasExistingAuthorization && !existingCoversAllScopes;
        var mustValidateConsentTicket =
            oauthApp.RequireConsent || scopesExpandedBeyondExisting || hasPromptConsent;
        var needsConsentPrompt =
            hasPromptConsent
            || scopesExpandedBeyondExisting
            || (oauthApp.RequireConsent && !existingCoversAllScopes);

        if (HttpMethods.IsGet(Request.Method))
        {
            if (needsConsentPrompt)
            {
                return await RedirectToConsentAsync(request, oauthApp, userId, clientId, ct);
            }
        }
        else if (HttpMethods.IsPost(Request.Method))
        {
            var deniedOrInvalid = ValidateAuthorizePostConsent(
                request,
                userId,
                clientId,
                mustValidateConsentTicket
            );
            if (deniedOrInvalid is not null)
            {
                return deniedOrInvalid;
            }
        }

        // Step 4: Persist/reuse durable per-user permanent authorization via mediator handler
        if (string.IsNullOrWhiteSpace(openIddictAppId))
        {
            _logger.LogWarning(
                "Refusing to issue OIDC authorization code without OpenIddict application record for client {ClientId}.",
                clientId
            );
            return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        var authorizationResult = await _mediator.Send(
            new EnsureOidcPermanentAuthorizationCommand(
                userGuid,
                openIddictAppId,
                principalFamily,
                userTenantId,
                requestedScopes
            ),
            ct
        );
        if (!authorizationResult.IsSuccess || string.IsNullOrWhiteSpace(authorizationResult.Value))
        {
            return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        // Step 5: Build OIDC principal bound to the durable authorization + issue auth code
        var oidcPrincipal = await BuildOidcPrincipalAsync(principal, request);
        if (oidcPrincipal is null)
        {
            return Forbid("OidcSession");
        }

        oidcPrincipal.SetAuthorizationId(authorizationResult.Value);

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
