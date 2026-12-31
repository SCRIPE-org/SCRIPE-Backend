using System.Security.Claims;
using System.Text.Json;
using API.Security;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Options;
using global::Identity.Application.Queries.GetOidcIdentity;
using global::Identity.Application.Services;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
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
    private readonly IOpenIddictAuthorizationManager? _authorizationManager;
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
        IOptions<TenancySettings>? tenancyOptions = null,
        IOpenIddictAuthorizationManager? authorizationManager = null
    )
    {
        _applicationManager = applicationManager;
        _authorizationManager = authorizationManager;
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
            if (result is { Succeeded: true })
            {
                await HttpContext.SignOutAsync("OidcSession");
            }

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

        // Step 3: Resolve existing permanent authorization & enforce consent (no silent scope growth)
        var requestedScopes = request.GetScopes();
        var ct = HttpContext.RequestAborted;
        var authorizationManager =
            _authorizationManager
            ?? HttpContext.RequestServices?.GetService<IOpenIddictAuthorizationManager>();

        object? openIddictApp = null;
        string? openIddictAppId = null;
        object? existingAuthorization = null;
        var existingCoversAllScopes = false;
        var hasPromptConsent = request.HasPromptValue("consent");

        if (!string.IsNullOrWhiteSpace(clientId) && authorizationManager is not null)
        {
            openIddictApp = await _applicationManager.FindByClientIdAsync(clientId, ct);
            if (openIddictApp is not null)
            {
                openIddictAppId = await _applicationManager.GetIdAsync(openIddictApp, ct);
            }

            if (!string.IsNullOrWhiteSpace(openIddictAppId))
            {
                (existingAuthorization, existingCoversAllScopes) =
                    await FindMatchingPermanentAuthorizationAsync(
                        authorizationManager,
                        userGuid,
                        openIddictAppId,
                        principalFamily,
                        userTenantId,
                        requestedScopes,
                        ct
                    );
            }
        }

        // Force fresh explicit consent whenever scopes exceed an existing permanent authorization,
        // when prompt=consent is requested, or when RequireConsent is set without a covering grant.
        var scopesExpandedBeyondExisting =
            existingAuthorization is not null && !existingCoversAllScopes;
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
                // CSRF PROTECTION: Generate a secure consent_ticket
                var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var ticketData = $"{userId}|{clientId}|{request.Scope}|{timestamp}";
                var consentTicket = _protector.Protect(ticketData);

                var decoupleInteractive =
                    _federationOptions?.Value is
                    { Enabled: true, DecoupleIdpInteractiveFrontendUrl: true };
                var frontendUrl =
                    !decoupleInteractive
                    && oauthApp.TenantId.HasValue
                    && _tenantUrlResolver is not null
                        ? (
                            await _tenantUrlResolver.GetFrontendBaseUrlAsync(
                                oauthApp.TenantId.Value,
                                ct
                            )
                        ).TrimEnd('/')
                        : OidcInteractiveUrlResolver.ResolveInteractiveFrontendBaseUrl(
                            _configuration,
                            _tenantUrlResolver,
                            _federationOptions,
                            _tenancyOptions
                        );
                var oidcQueryString = BuildOidcQueryString(request);
                var displayName = oauthApp.DisplayName ?? clientId;

                var consentUrl =
                    $"{frontendUrl}/authorize?{oidcQueryString}&display_name={Uri.EscapeDataString(displayName ?? "")}&consent_ticket={Uri.EscapeDataString(consentTicket)}";

                return Redirect(consentUrl);
            }
        }
        else if (HttpMethods.IsPost(Request.Method))
        {
            if (!Request.HasFormContentType)
            {
                return Forbid("OidcSession");
            }

            if (
                mustValidateConsentTicket
                && !ValidateConsentTicket(
                    Request.Form["consent_ticket"].ToString(),
                    userId,
                    clientId,
                    request.Scope
                )
            )
            {
                return Forbid("OidcSession");
            }

            // Explicit Deny: let OpenIddict redirect ONLY to the pre-registered redirect_uri
            // with error=access_denied (blocks client-side open redirect and javascript: XSS).
            if (IsConsentDenied(Request.Form))
            {
                return Forbid(
                    properties: new AuthenticationProperties(
                        new Dictionary<string, string?>
                        {
                            [OpenIddictServerAspNetCoreConstants.Properties.Error] =
                                OpenIddictConstants.Errors.AccessDenied,
                            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] =
                                "The user denied access to this application.",
                        }
                    ),
                    authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
                );
            }
        }

        // Step 4: Persist/reuse durable per-user permanent authorization bound to tenant + principalType
        if (authorizationManager is null || string.IsNullOrWhiteSpace(openIddictAppId))
        {
            _logger.LogWarning(
                "Refusing to issue OIDC authorization code without OpenIddict authorization manager or application record for client {ClientId}.",
                clientId
            );
            return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        var authorization = await EnsurePermanentAuthorizationAsync(
            authorizationManager,
            existingAuthorization,
            existingCoversAllScopes,
            userGuid,
            openIddictAppId,
            principalFamily,
            userTenantId,
            requestedScopes,
            ct
        );
        var authorizationId = await authorizationManager.GetIdAsync(authorization, ct);
        if (string.IsNullOrWhiteSpace(authorizationId))
        {
            return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        // Step 5: Build OIDC principal bound to the durable authorization + issue auth code
        var oidcPrincipal = await BuildOidcPrincipalAsync(principal, request);
        if (oidcPrincipal is null)
        {
            return Forbid("OidcSession");
        }

        oidcPrincipal.SetAuthorizationId(authorizationId);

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

    private static async Task<(object? Authorization, bool CoversAllScopes)> FindMatchingPermanentAuthorizationAsync(
        IOpenIddictAuthorizationManager authorizationManager,
        Guid userId,
        string openIddictAppId,
        string principalFamily,
        Guid? tenantId,
        IEnumerable<string> requestedScopes,
        CancellationToken ct
    )
    {
        object? fallbackExisting = null;
        await foreach (
            var candidate in authorizationManager.FindAsync(
                subject: userId.ToString("D"),
                client: openIddictAppId,
                status: OpenIddictConstants.Statuses.Valid,
                type: OpenIddictConstants.AuthorizationTypes.Permanent,
                scopes: null,
                cancellationToken: ct
            )
        )
        {
            var subject = await authorizationManager.GetSubjectAsync(candidate, ct);
            var properties = await authorizationManager.GetPropertiesAsync(candidate, ct);
            if (
                !OidcAuthorizationOwnership.Matches(
                    subject,
                    properties,
                    userId,
                    principalFamily,
                    tenantId
                )
            )
            {
                continue;
            }

            var scopes = await authorizationManager.GetScopesAsync(candidate, ct);
            if (OidcAuthorizationOwnership.CoversAllScopes(scopes, requestedScopes))
            {
                return (candidate, true);
            }

            fallbackExisting ??= candidate;
        }

        return (fallbackExisting, false);
    }

    private static async Task<object> EnsurePermanentAuthorizationAsync(
        IOpenIddictAuthorizationManager authorizationManager,
        object? existingAuthorization,
        bool existingCoversAllScopes,
        Guid userId,
        string openIddictAppId,
        string principalFamily,
        Guid? tenantId,
        IEnumerable<string> requestedScopes,
        CancellationToken ct
    )
    {
        if (existingAuthorization is not null && existingCoversAllScopes)
            return existingAuthorization;

        var tenantProperty = OidcAuthorizationOwnership.FormatTenantProperty(tenantId);

        if (existingAuthorization is not null)
        {
            var updateDescriptor = new OpenIddictAuthorizationDescriptor();
            await authorizationManager.PopulateAsync(updateDescriptor, existingAuthorization, ct);
            updateDescriptor.Scopes.UnionWith(requestedScopes);
            updateDescriptor.Properties[OidcGrantConstants.AuthorizationTenantProperty] =
                JsonSerializer.SerializeToElement(tenantProperty);
            updateDescriptor.Properties[OidcGrantConstants.AuthorizationPrincipalTypeProperty] =
                JsonSerializer.SerializeToElement(principalFamily);
            await authorizationManager.UpdateAsync(existingAuthorization, updateDescriptor, ct);
            return existingAuthorization;
        }

        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = openIddictAppId,
            Subject = userId.ToString("D"),
            Status = OpenIddictConstants.Statuses.Valid,
            Type = OpenIddictConstants.AuthorizationTypes.Permanent,
        };
        descriptor.Scopes.UnionWith(requestedScopes);
        descriptor.Properties[OidcGrantConstants.AuthorizationTenantProperty] =
            JsonSerializer.SerializeToElement(tenantProperty);
        descriptor.Properties[OidcGrantConstants.AuthorizationPrincipalTypeProperty] =
            JsonSerializer.SerializeToElement(principalFamily);

        return await authorizationManager.CreateAsync(descriptor, ct);
    }
}
