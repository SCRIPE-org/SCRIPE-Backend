using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Controller for handling SAML 2.0 Single Sign-On (SP-Initiated Flow).
/// Mirrors the exact logic in OidcClientController but utilizes XML AuthnRequests and Assertions.
/// The ACS endpoint never places access/refresh tokens in the browser-navigated redirect URL —
/// it mints a short-lived, single-use opaque code (bound to a state value) and the frontend
/// exchanges that code via <see cref="Callback"/> to receive the JWTs in the response body,
/// exactly like the OIDC code+state exchange in <c>OidcClientController</c>.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/saml")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]
public class SamlClientController : ControllerBase
{
    private readonly ISamlClientService _samlClientService;
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICacheService _cache;
    private readonly ILocalizer _l;

    private static readonly TimeSpan SamlLoginCodeLifetime = TimeSpan.FromMinutes(2);

    public SamlClientController(
        ISamlClientService samlClientService,
        ISender mediator,
        IIdEncryptionService idEncryption,
        ICacheService cache,
        ILocalizer localizer
    )
    {
        _samlClientService = samlClientService;
        _mediator = mediator;
        _idEncryption = idEncryption;
        _cache = cache;
        _l = localizer;
    }

    /// <summary>
    /// Initiates the SAML SSO flow by generating an AuthnRequest and redirecting the user to the IdP.
    /// </summary>
    [HttpGet("login")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Login(
        [FromQuery] [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid? providerId,
        [FromQuery] string? redirectUri
    )
    {
        if (providerId == null || providerId == Guid.Empty)
            return this.BadRequestError(_l["sso.invalidProviderId"]);

        // SECURITY: redirectUri becomes the SAML RelayState, which the IdP echoes back
        // verbatim on the ACS callback and is then used as the target of a real
        // Redirect() carrying a live code+state exchange pair (see AssertionConsumerService).
        // An attacker-supplied absolute/off-origin value would let a victim authenticate
        // for real and have their session tokens redirected straight to the attacker's
        // origin — never accept anything but a same-app relative path here.
        var safeRedirectUri = IsSafeRelativeRedirectTarget(redirectUri) ? redirectUri : null;

        try
        {
            return await _samlClientService.CreateLoginRequestAsync(
                providerId.Value,
                safeRedirectUri
            );
        }
        catch (InvalidOperationException ex)
        {
            return this.NotFoundError(ex.Message);
        }
    }

    /// <summary>
    /// Assertion Consumer Service (ACS) Endpoint.
    /// The external IdP posts the XML SAML Assertion here after the user authenticates.
    /// Analyzes the assertion, links accounts, and issues SCRIPE JWT tokens.
    /// </summary>
    [HttpPost("acs/{providerId}")]
    [AllowAnonymous]
    public async Task<IActionResult> AssertionConsumerService(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid providerId,
        CancellationToken ct
    )
    {
        string? relayState = null;
        try
        {
            if (providerId == Guid.Empty)
                return this.BadRequestError(_l["sso.invalidProviderId"]);

            // 1. Process and validate the SAML assertion
            var (principal, state) = await _samlClientService.ValidateAssertionAsync(
                providerId,
                Request
            );
            relayState = state;

            // 2. Extract standard claims from the validated principal
            var email =
                principal.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                ?? principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            var name =
                (principal.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? email)
                ?? string.Empty;

            // NameIdentifier (NameID) is usually the robust unique subject identifier in SAML
            var subject = principal
                .FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)
                ?.Value;

            if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(email))
            {
                return this.BadRequestError(_l["sso.missingClaims"]);
            }

            // 3. Dispatch the command to handle auto-linking and session creation
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            var authResult = await _mediator.Send(
                new AuthenticateExternalSamlUserCommand(
                    ProviderId: providerId,
                    Subject: subject,
                    Email: email,
                    Name: name,
                    IpAddress: ipAddress
                )
            );

            if (!authResult.IsSuccess)
            {
                if (authResult.Error.Code == "NO_LINKED_ACCOUNT")
                {
                    var errorUrl = IsSafeRelativeRedirectTarget(relayState)
                        ? relayState!
                        : "/login";
                    return Redirect($"{errorUrl}?error=no_linked_account_saml");
                }
                return this.ErrorResult(authResult.Error);
            }

            var result = authResult.Value;

            // SECURITY: Never place access/refresh tokens in the browser-navigated redirect URL
            // (browser history, access logs, CDN/proxy logs, Referer headers). Mint a short-lived,
            // single-use opaque code bound to a random state value instead — the frontend exchanges
            // it via POST Callback() to receive the JWTs in the response body, mirroring the OIDC
            // authorization-code exchange pattern used by OidcClientController.
            var code = Guid.NewGuid().ToString("N");
            var exchangeState = Guid.NewGuid().ToString("N");
            var cacheKey = $"saml-login-code:{code}";
            await _cache.SetAsync(
                cacheKey,
                new global::Identity.Application.DTOs.Auth.SamlPendingLoginData
                {
                    State = exchangeState,
                    AccessToken = result.AccessToken,
                    RefreshToken = result.RefreshToken,
                    Type = result.Type,
                    SubscriptionStatus = result.SubscriptionStatus,
                    GracePhase = result.GracePhase,
                    EditionName = result.EditionName,
                },
                SamlLoginCodeLifetime,
                ct
            );

            var successUrl = IsSafeRelativeRedirectTarget(relayState)
                ? relayState!
                : "/sso/saml/callback";
            return Redirect($"{successUrl}?code={code}&state={exchangeState}");
        }
        catch (Exception)
        {
            var formRelayState = Request.Form["RelayState"].ToString();
            var candidate = !string.IsNullOrEmpty(relayState) ? relayState : formRelayState;
            var errorUrl = IsSafeRelativeRedirectTarget(candidate) ? candidate! : "/login";
            return Redirect($"{errorUrl}?error=saml_callback_failed");
        }
    }

    /// <summary>
    /// True only for a same-app relative path: a single leading '/' not followed by another
    /// '/' or '\' (both of which browsers/redirect clients normalize to a protocol-relative,
    /// i.e. off-origin, target). Anything else — an absolute URL, empty, or null — is rejected.
    /// This endpoint only ever needs to redirect within our own SPA, so "relative only" is
    /// both the safe default and the only shape a legitimate caller sends.
    /// </summary>
    private static bool IsSafeRelativeRedirectTarget(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return false;

        return path.StartsWith('/')
            && !path.StartsWith("//", StringComparison.Ordinal)
            && !path.StartsWith("/\\", StringComparison.Ordinal);
    }

    /// <summary>
    /// Redeems the short-lived, single-use code minted by <see cref="AssertionConsumerService"/>.
    /// Returns the JWT access/refresh tokens in the response body only — never in a URL —
    /// mirroring the OIDC callback exchange in <c>OidcClientController.Callback</c>.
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
        return Ok(
            new
            {
                type = authResult.Type,
                accessToken = authResult.AccessToken,
                refreshToken = authResult.RefreshToken,
                subscriptionStatus = authResult.SubscriptionStatus,
                gracePhase = authResult.GracePhase,
                editionName = authResult.EditionName,
            }
        );
    }
}

// â”€â”€â”€ Request DTOs â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Represents the SamlCallbackRequest type.
/// </summary>
public record SamlCallbackRequest(string Code, string State);
