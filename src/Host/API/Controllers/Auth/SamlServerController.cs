using System.Security.Claims;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.GetOidcIdentity;
using global::Identity.Application.Queries.GetOidcProfileClaims;
using global::Identity.Application.Queries.OAuthApplication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace API.Controllers;

/// <summary>
/// SAML Server endpoints — SCRIPE as Identity Provider (IdP).
/// Handles incoming AuthnRequests from external Service Providers (SPs) and generates signed SAML Assertions.
/// The interactive user is authenticated through the same browser session cookie the OIDC authorize flow uses
/// (<c>OidcSession</c>, established by <c>/oidc/login</c> from the SPA refresh cookie), so an SP-initiated request from a
/// signed-in SCRIPE user completes seamlessly and an anonymous browser is bounced through the SPA login and back.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/saml")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]
public sealed partial class SamlServerController : ControllerBase
{
    private const string OidcSessionScheme = "OidcSession";
    private const string ResumeKeyPrefix = "auth:saml-idp-resume:";
    private const string ResumeUsedKeyPrefix = "auth:saml-idp-resume-used:";
    private static readonly TimeSpan ResumeLifetime = TimeSpan.FromMinutes(10);

    private readonly ISamlServerService _samlServerService;
    private readonly ISender _mediator;
    private readonly ICacheService _cache;
    private readonly ILogger<SamlServerController> _logger;
    private readonly string _refreshCookieName;

    /// <summary>
    /// Initializes a new instance of <see cref="SamlServerController"/>.
    /// </summary>
    public SamlServerController(
        ISamlServerService samlServerService,
        ISender mediator,
        ICacheService cache,
        ILogger<SamlServerController> logger,
        IOptions<BrandingSettings>? brandingOptions = null
    )
    {
        _samlServerService = samlServerService;
        _mediator = mediator;
        _cache = cache;
        _logger = logger;
        _refreshCookieName = brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
    }

    /// <summary>
    /// Single Sign-On Service (SSO) Endpoint.
    /// External SPs send their SAML AuthnRequest here (HTTP-Redirect <c>GET ?SAMLRequest=…&amp;RelayState=…[&amp;Signature=…]</c> or
    /// HTTP-POST form <c>SAMLRequest</c>/<c>RelayState</c>). The request is validated against the registered application
    /// (issuer, ACS URL, optional request signature), the user is authenticated via the <c>OidcSession</c> cookie
    /// (anonymous browsers are redirected to <c>/oidc/login</c> and return here; POST requests resume via the internal
    /// single-use <c>?resume=</c> handle), and a signed assertion is auto-posted to the registered ACS URL.
    /// </summary>
    [HttpGet("sso")]
    [HttpPost("sso")]
    [AllowAnonymous]
    public async Task<IActionResult> SingleSignOnService(
        [FromQuery] string? resume,
        CancellationToken ct
    )
    {
        HttpRequest samlRequest = Request;

        if (HttpMethods.IsPost(Request.Method))
        {
            if (!Request.HasFormContentType)
                return this.BadRequestError("Invalid SAML Request: expected a form post");

            await Request.ReadFormAsync(ct);
        }
        else if (!string.IsNullOrEmpty(resume) && !Request.Query.ContainsKey("SAMLRequest"))
        {
            if (string.IsNullOrWhiteSpace(resume))
            {
                return this.BadRequestError(
                    "The SAML sign-in request expired. Please start again from the application."
                );
            }

            var hash = Identity.Application.Abstractions.ExternalAuthTokenHash.Hash(resume.Trim());
            var key = ResumeKeyPrefix + hash;
            var usedKey = ResumeUsedKeyPrefix + hash;
            var pending = await _cache.GetAsync<SamlPendingSsoRequest>(key, ct);
            var claimed =
                pending is not null && await _cache.TryAddAsync(usedKey, "1", ResumeLifetime, ct);
            await _cache.RemoveAsync(key, ct); // single use

            if (pending is null || !claimed)
            {
                return this.BadRequestError(
                    "The SAML sign-in request expired. Please start again from the application."
                );
            }

            samlRequest = BuildSyntheticPostRequest(pending);
        }

        // 1. Extract Issuer (SamlSpEntityId) from the incoming request to identify the calling Service Provider
        var issuer = await _samlServerService.ExtractIssuerAsync(samlRequest);
        if (string.IsNullOrEmpty(issuer))
            return this.BadRequestError("Invalid SAML Request: Missing Issuer");

        // 2. Authenticate the interactive user through the OidcSession browser cookie and bind it
        //    to an active refresh-token session BEFORE looking up tenant-scoped SP registrations.
        var session = await HttpContext.AuthenticateAsync(OidcSessionScheme);
        if (!session.Succeeded || session.Principal is null)
            return await RedirectToLoginAsync(samlRequest, issuer, ct);

        var principal = session.Principal;
        if (!Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            return Unauthorized();

        if (
            !AccountPrincipalTypes.TryReadSessionPrincipal(principal, out var isOperationalUser)
            || !await IsOidcSessionActiveAsync(userId, isOperationalUser, ct)
        )
        {
            await HttpContext.SignOutAsync(OidcSessionScheme);
            return await RedirectToLoginAsync(samlRequest, issuer, ct);
        }

        Guid? userTenantId = Guid.TryParse(principal.FindFirst("tenantId")?.Value, out var tenantId)
            ? tenantId
            : null;

        // 3. Look up SP scoped to platform-wide apps or the authenticated principal's tenant
        var appResult = await _mediator.Send(
            new GetOAuthApplicationBySamlIssuerQuery(issuer, userTenantId),
            ct
        );
        var application = appResult.IsSuccess ? appResult.Value : null;
        if (application is null || !application.IsActive)
            return this.BadRequestError("Unregistered SAML Service Provider");

        // 4. Validate the AuthnRequest against the registration (issuer, ACS URL, signature when a certificate is registered)
        var processed = await _samlServerService.ProcessAuthnRequestAsync(application, samlRequest);
        if (!processed.IsSuccess)
            return this.ErrorResult(processed.Error);

        var context = processed.Value;

        // A tenant-scoped application only serves users of that tenant (same rule as /connect/authorize).
        if (application.TenantId.HasValue && application.TenantId != userTenantId)
        {
            return this.ErrorResult(
                Error.Forbidden(
                    "SAML_TENANT_MISMATCH",
                    "This application is not available for your organization."
                )
            );
        }

        // 5. Resolve the asserted attributes (the session cookie carries only id / username / tenant).
        var profileResult = await _mediator.Send(
            new GetOidcProfileClaimsQuery(userId, isOperationalUser, ["openid", "profile", "email"]),
            ct
        );
        if (!profileResult.IsSuccess || string.IsNullOrWhiteSpace(profileResult.Value.Email))
            return Unauthorized();

        var profile = profileResult.Value;
        var claims = new Dictionary<string, string> { ["email"] = profile.Email! };
        if (userTenantId.HasValue)
            claims["tenantId"] = userTenantId.Value.ToString();
        if (!string.IsNullOrWhiteSpace(profile.FirstName))
            claims["firstName"] = profile.FirstName;
        if (!string.IsNullOrWhiteSpace(profile.LastName))
            claims["lastName"] = profile.LastName;
        var displayName = $"{profile.FirstName} {profile.LastName}".Trim();
        if (displayName.Length > 0)
            claims["displayName"] = displayName;

        // 5. Emit the signed assertion, auto-posted to the REGISTERED ACS URL.
        try
        {
            return await _samlServerService.GenerateAssertionAsync(
                application,
                context,
                profile.Email!,
                claims
            );
        }
        catch (InvalidOperationException ex)
        {
            // Missing / invalid signing certificate configuration: operator problem, never leaked to the browser.
            _logger.LogError(ex, "SAML IdP signing certificate is not configured correctly");
            return this.ErrorResult(
                Error.ServiceUnavailable(
                    "SAML_IDP_NOT_CONFIGURED",
                    "SAML sign-in is temporarily unavailable."
                )
            );
        }
    }

    /// <summary>
    /// SAML Metadata Endpoint.
    /// External SPs use this XML (entity id, SSO endpoints, public signing certificate) to automatically configure trust
    /// with the SCRIPE IdP.
    /// </summary>
    [HttpGet("metadata")]
    [AllowAnonymous]
    public IActionResult Metadata()
    {
        try
        {
            return _samlServerService.GetMetadata();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "SAML IdP signing certificate is not configured correctly");
            return this.ErrorResult(
                Error.ServiceUnavailable(
                    "SAML_IDP_NOT_CONFIGURED",
                    "SAML metadata is temporarily unavailable."
                )
            );
        }
    }
}
