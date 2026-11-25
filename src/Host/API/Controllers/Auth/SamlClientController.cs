using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Options;
using global::Identity.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace API.Controllers;

/// <summary>
/// Controller for handling SAML 2.0 Single Sign-On (SP-Initiated Flow).
/// Mirrors the exact logic in OidcClientController but utilizes XML AuthnRequests and Assertions.
/// The SAML RelayState is a single-use server-side ticket (never a URL), the ACS callback redirects to the
/// resolved, validated FRONTEND origin (never a relative path on the API host), and the endpoint never places
/// access/refresh tokens (or the pending-2FA token) in a URL — it mints a short-lived, single-use opaque code
/// (bound to a state value) redeemed via <c>POST /api/v1/auth/sso/handoff</c> (unified handoff) or
/// <see cref="Callback"/> (legacy fallback).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/saml")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]
public sealed partial class SamlClientController : ControllerBase
{
    private const string FrontendCallbackPath = "/sso/saml/callback";
    private const string CentralContinuePath = "/sso/continue";
    private const string CentralCallbackPath = "/sso/callback";
    private const string FrontendLoginPath = "/login";
    private const string GenericFailureCode = "saml_callback_failed";

    private static readonly TimeSpan SamlLoginCodeLifetime = TimeSpan.FromMinutes(2);

    private readonly ISamlClientService _samlClientService;
    private readonly ISender _mediator;
    private readonly ICacheService _cache;
    private readonly ILocalizer _l;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IExternalRedirectUriValidator _redirectUriValidator;
    private readonly ILogger<SamlClientController> _logger;
    private readonly IExternalAuthHandoffStore? _handoffStore;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;
    private readonly IOptions<TenancySettings>? _tenancySettings;
    private readonly ITenantOriginOwnershipValidator? _tenantOriginOwnershipValidator;

    /// <summary>
    /// Initializes a new instance of <see cref="SamlClientController"/>.
    /// </summary>
    public SamlClientController(
        ISamlClientService samlClientService,
        ISender mediator,
        ICacheService cache,
        ILocalizer localizer,
        ITenantUrlResolver urlResolver,
        IExternalRedirectUriValidator redirectUriValidator,
        ILogger<SamlClientController> logger,
        IExternalAuthHandoffStore? handoffStore = null,
        IOptions<CentralFederationOptions>? federationOptions = null,
        IOptions<TenancySettings>? tenancySettings = null,
        ITenantOriginOwnershipValidator? tenantOriginOwnershipValidator = null
    )
    {
        _samlClientService = samlClientService;
        _mediator = mediator;
        _cache = cache;
        _l = localizer;
        _urlResolver = urlResolver;
        _redirectUriValidator = redirectUriValidator;
        _logger = logger;
        _handoffStore = handoffStore;
        _federationOptions = federationOptions;
        _tenancySettings = tenancySettings;
        _tenantOriginOwnershipValidator = tenantOriginOwnershipValidator;
    }

    /// <summary>
    /// Initiates the SAML SSO flow by generating an AuthnRequest and redirecting the user to the IdP.
    /// Validates <c>returnOrigin</c>/<c>redirectUri</c> and captures sanitized <c>returnPath</c>, target tenant,
    /// and <c>staySignedIn</c> inside the server-side state ticket.
    /// </summary>
    [HttpGet("login")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Login(
        [FromQuery] [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid? providerId,
        [FromQuery] string? redirectUri = null,
        [FromQuery] string? returnOrigin = null,
        [FromQuery] string? returnPath = null,
        [FromQuery] string? targetTenantId = null,
        [FromQuery] string? targetTenantCode = null,
        [FromQuery] bool staySignedIn = false,
        [FromQuery] string? browserBindingHash = null,
        CancellationToken ct = default
    )
    {
        if (providerId == null || providerId == Guid.Empty)
            return this.BadRequestError(_l["sso.invalidProviderId"]);

        var useUnified = _federationOptions?.Value.IsUnifiedHandoffActive ?? false;
        var bindingHash = browserBindingHash?.Trim();
        if (useUnified && !ExternalAuthTokenHash.IsValidSha256Base64Url(bindingHash))
        {
            var safeOrigin = await ResolveSafeInitiationOriginAsync(returnOrigin, redirectUri, ct);
            return FailureRedirect(safeOrigin, isLink: false, "sso_csrf_failed");
        }

        var effectiveBindingHash = useUnified ? bindingHash : null;
        var hasContext =
            !string.IsNullOrWhiteSpace(returnOrigin)
            || !string.IsNullOrWhiteSpace(returnPath)
            || !string.IsNullOrWhiteSpace(targetTenantId)
            || !string.IsNullOrWhiteSpace(targetTenantCode)
            || staySignedIn
            || effectiveBindingHash is not null;

        var result = hasContext
            ? await _samlClientService.CreateLoginRequestUrlWithContextAsync(
                providerId.Value,
                redirectUri,
                new ExternalLoginInitiationContext(
                    ReturnOrigin: returnOrigin,
                    ReturnPath: returnPath,
                    TargetTenantId: targetTenantId,
                    TargetTenantCode: targetTenantCode,
                    StaySignedIn: staySignedIn,
                    BrowserBindingHash: effectiveBindingHash
                ),
                ct
            )
            : await _samlClientService.CreateLoginRequestUrlAsync(
                providerId.Value,
                redirectUri,
                ct
            );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Redirect(result.Value);
    }

    /// <summary>
    /// Assertion Consumer Service (ACS) Endpoint.
    /// The external IdP posts the XML SAML Assertion (and the RelayState ticket handle) here after the user authenticates.
    /// Validates the assertion, then either logs in / auto-links (login) or links the identity to the admin recorded in
    /// the ticket (link) and 302-redirects the browser to the validated frontend origin:
    /// <list type="bullet">
    /// <item>login success: <c>{origin}/sso/saml/callback?code=…&amp;state=…</c> (exchange via <c>POST callback</c>)</item>
    /// <item>link success: <c>{origin}/sso/saml/callback?linked=1</c></item>
    /// <item>failure: <c>{origin}/login?error=&lt;code&gt;</c> (login) or <c>{origin}/sso/saml/callback?error=&lt;code&gt;</c> (link)</item>
    /// </list>
    /// </summary>
    [HttpPost("acs/{providerId}")]
    [AllowAnonymous]
    public async Task<IActionResult> AssertionConsumerService(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid providerId,
        CancellationToken ct
    )
    {
        if (providerId == Guid.Empty)
            return this.BadRequestError(_l["sso.invalidProviderId"]);

        var validation = await _samlClientService.ValidateAssertionAsync(providerId, Request, ct);
        var ticket = validation.Ticket;
        var isLink = ticket is not null && ticket.Purpose == ExternalAuthPurposes.Link;
        var origin = await ResolveFrontendOriginAsync(ticket, validation.FallbackOrigin, ct);

        if (!validation.Succeeded || validation.Principal is null || ticket is null)
        {
            _logger.LogWarning(
                "SAML ACS rejected for provider {ProviderId}: {Code}",
                providerId,
                validation.ErrorCode
            );
            return FailureRedirect(origin, isLink, GenericFailureCode);
        }

        var principal = validation.Principal;
        if (ticket is null)
            return FailureRedirect(origin, isLink, GenericFailureCode);

        var subject = ExtractSubject(principal);
        if (string.IsNullOrWhiteSpace(subject))
            return FailureRedirect(origin, isLink, "saml_missing_claims");

        var email = ExtractEmail(principal, subject) ?? string.Empty;
        var name = ExtractDisplayName(principal) ?? (email.Length > 0 ? email : subject);

        var returnPath = ReturnPathSanitizer.Sanitize(
            ticket.ReturnPath,
            isLink ? "/account/security" : "/"
        );

        var unifiedHandoffActive =
            (_federationOptions?.Value.IsUnifiedHandoffActive ?? false) && _handoffStore is not null;

        var authResult = await _mediator.Send(
            new AuthenticateExternalSamlUserCommand(
                ProviderId: providerId,
                Subject: subject,
                Email: email,
                Name: name,
                IpAddress: HttpContext.Connection.RemoteIpAddress?.ToString(),
                MfaSatisfied: validation.MfaSatisfied,
                Purpose: ticket.Purpose,
                // Link target comes ONLY from the server-side ticket.
                LinkAdminId: isLink ? ticket.LinkAdminId : null,
                LinkTenantId: isLink ? ticket.LinkTenantId : null,
                StaySignedIn: ticket.StaySignedIn,
                TargetTenantId: ticket.TargetTenantId,
                ReturnOrigin: origin,
                ReturnPath: returnPath,
                TargetTenantCode: ticket.TargetTenantCode,
                DeferLinkCommit: unifiedHandoffActive,
                BrowserBindingHash: isLink ? null : ticket.BrowserBindingHash
            ),
            ct
        );

        if (!authResult.IsSuccess)
            return FailureRedirect(origin, isLink, MapFailureCode(authResult.Error));

        var result = authResult.Value;
        if (
            !result.RequiresWorkspaceSelection
            && Uri.TryCreate(origin, UriKind.Absolute, out var originUri)
        )
        {
            var ownershipError =
                _tenantOriginOwnershipValidator is not null
                    ? await _tenantOriginOwnershipValidator.ValidateAsync(
                        originUri,
                        result.TargetTenantId ?? ticket.TargetTenantId,
                        result.TargetTenantCode ?? ticket.TargetTenantCode,
                        ct
                    )
                    : await PostMfaHandoffHelper.ValidateTenantOriginOwnershipAsync(
                        originUri,
                        result.TargetTenantId ?? ticket.TargetTenantId,
                        result.TargetTenantCode ?? ticket.TargetTenantCode,
                        null,
                        ct
                    );
            if (ownershipError is not null)
            {
                var safeFallbackOrigin =
                    _tenancySettings?.Value.GetEffectiveAuthBaseUrl()
                    ?? _urlResolver.GetPlatformUrl(string.Empty).TrimEnd('/');
                return FailureRedirect(safeFallbackOrigin, isLink, "cross_tenant_origin_forbidden");
            }
        }

        if (unifiedHandoffActive)
        {
            return await RedirectViaUnifiedHandoffAsync(
                origin,
                returnPath,
                isLink,
                ticket,
                result,
                ct
            );
        }

        if (isLink)
            return Redirect($"{origin}{FrontendCallbackPath}?linked=1");

        // SECURITY: Never place access/refresh tokens (or the pending-2FA token) in the redirect URL.
        return await IssueLegacyLoginCodeRedirectAsync(origin, result, ct);
    }
}
