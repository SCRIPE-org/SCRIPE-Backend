using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Controller for handling SAML 2.0 Single Sign-On (SP-Initiated Flow).
/// Mirrors the exact logic in OidcClientController but utilizes XML AuthnRequests and Assertions.
/// The SAML RelayState is a single-use server-side ticket (never a URL), the ACS callback redirects to the
/// resolved, validated FRONTEND origin (never a relative path on the API host), and the endpoint never places
/// access/refresh tokens (or the pending-2FA token) in a URL — it mints a short-lived, single-use opaque code
/// (bound to a state value) that the frontend exchanges via <see cref="Callback"/> to receive the result in the body,
/// exactly like the OIDC code+state exchange in <c>OidcClientController</c>.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/saml")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]
public sealed partial class SamlClientController : ControllerBase
{
    private const string FrontendCallbackPath = "/sso/saml/callback";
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
        ILogger<SamlClientController> logger
    )
    {
        _samlClientService = samlClientService;
        _mediator = mediator;
        _cache = cache;
        _l = localizer;
        _urlResolver = urlResolver;
        _redirectUriValidator = redirectUriValidator;
        _logger = logger;
    }

    /// <summary>
    /// Initiates the SAML SSO flow by generating an AuthnRequest and redirecting the user to the IdP.
    /// <c>redirectUri</c> is an optional absolute FRONTEND URL; only its origin is used, and only when the platform
    /// allow-list accepts it (otherwise the tenant / platform frontend is used). Relative paths are ignored.
    /// </summary>
    [HttpGet("login")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Login(
        [FromQuery] [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid? providerId,
        [FromQuery] string? redirectUri,
        CancellationToken ct
    )
    {
        if (providerId == null || providerId == Guid.Empty)
            return this.BadRequestError(_l["sso.invalidProviderId"]);

        var result = await _samlClientService.CreateLoginRequestUrlAsync(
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

        var subject = ExtractSubject(principal);
        if (string.IsNullOrWhiteSpace(subject))
            return FailureRedirect(origin, isLink, "saml_missing_claims");

        var email = ExtractEmail(principal, subject) ?? string.Empty;
        var name = ExtractDisplayName(principal) ?? (email.Length > 0 ? email : subject);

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
                LinkTenantId: isLink ? ticket.LinkTenantId : null
            ),
            ct
        );

        if (!authResult.IsSuccess)
            return FailureRedirect(origin, isLink, MapFailureCode(authResult.Error));

        var result = authResult.Value;

        if (isLink)
            return Redirect($"{origin}{FrontendCallbackPath}?linked=1");

        // SECURITY: Never place access/refresh tokens (or the pending-2FA token) in the browser-navigated redirect URL
        // (browser history, access logs, CDN/proxy logs, Referer headers). Mint a short-lived, single-use opaque code
        // bound to a random state value instead — the frontend exchanges it via POST Callback().
        var code = Guid.NewGuid().ToString("N");
        var exchangeState = Guid.NewGuid().ToString("N");
        await _cache.SetAsync(
            $"saml-login-code:{code}",
            new SamlPendingLoginData
            {
                State = exchangeState,
                AccessToken = result.AccessToken,
                RefreshToken = result.RefreshToken,
                Type = result.Type,
                SubscriptionStatus = result.SubscriptionStatus,
                GracePhase = result.GracePhase,
                EditionName = result.EditionName,
                Requires2FA = result.Requires2FA,
                TwoFactorPendingToken = result.TwoFactorPendingToken,
                ExpiresAt = result.ExpiresAt,
                MustChangePassword = result.MustChangePassword,
                StaySignedIn = result.StaySignedIn,
                RequireMfaEnrollment = result.RequireMfaEnrollment,
            },
            SamlLoginCodeLifetime,
            ct
        );

        return Redirect($"{origin}{FrontendCallbackPath}?code={code}&state={exchangeState}");
    }

    /// <summary>
    /// Redeems the short-lived, single-use code minted by <see cref="AssertionConsumerService"/>.
    /// Returns the JWT access/refresh tokens in the response body only — never in a URL — mirroring the OIDC
    /// callback exchange in <c>OidcClientController.Callback</c>. When the account needs a SCRIPE second factor
    /// (<c>requires2FA = true</c>) the tokens are empty and <c>twoFactorPendingToken</c> must be redeemed through the
    /// existing 2FA verification endpoint.
    /// </summary>
    [HttpPost("callback")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Callback(
        [FromBody] SamlCallbackRequest request,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new CompleteSamlLoginCommand(request.Code, request.State),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        var authResult = result.Value;
        return this.ToIdempotentOkResult(
            result,
            new
            {
                type = authResult.Type,
                accessToken = authResult.AccessToken,
                refreshToken = authResult.RefreshToken,
                expiresAt = authResult.ExpiresAt,
                subscriptionStatus = authResult.SubscriptionStatus,
                gracePhase = authResult.GracePhase,
                editionName = authResult.EditionName,
                requires2FA = authResult.Requires2FA,
                twoFactorPendingToken = authResult.TwoFactorPendingToken,
                mustChangePassword = authResult.MustChangePassword,
                staySignedIn = authResult.StaySignedIn,
                requireMfaEnrollment = authResult.RequireMfaEnrollment,
            }
        );
    }
}
