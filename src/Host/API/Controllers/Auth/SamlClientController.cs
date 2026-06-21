using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Controller for handling SAML 2.0 Single Sign-On (SP-Initiated Flow).
/// Mirrors the exact logic in OidcClientController but utilizes XML AuthnRequests and Assertions.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/saml")]
[BelongsToModule("Auth")]
public class SamlClientController : ControllerBase
{
    private readonly ISamlClientService _samlClientService;
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public SamlClientController(
        ISamlClientService samlClientService,
        ISender mediator,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _samlClientService = samlClientService;
        _mediator = mediator;
        _idEncryption = idEncryption;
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
        [FromQuery] string providerId,
        [FromQuery] string? redirectUri
    )
    {
        if (string.IsNullOrEmpty(providerId))
            return BadRequest(new { error = _l.Required("providerId") });

        Guid? id = _idEncryption.TryDecrypt(providerId);
        if (id == null)
            return BadRequest(new { error = _l["sso.invalidProviderId"] });

        try
        {
            return await _samlClientService.CreateLoginRequestAsync(id.Value, redirectUri);
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    /// <summary>
    /// Assertion Consumer Service (ACS) Endpoint.
    /// The external IdP posts the XML SAML Assertion here after the user authenticates.
    /// Analyzes the assertion, links accounts, and issues SCRIPE JWT tokens.
    /// </summary>
    [HttpPost("acs/{providerId}")]
    [AllowAnonymous]
    public async Task<IActionResult> AssertionConsumerService(string providerId)
    {
        string? relayState = null;
        try
        {
            Guid? id = _idEncryption.TryDecrypt(providerId);
            if (id == null)
                return BadRequest(new { error = _l["sso.invalidProviderId"] });

            // 1. Process and validate the SAML assertion
            var (principal, state) = await _samlClientService.ValidateAssertionAsync(
                id.Value,
                Request
            );
            relayState = state;

            // 2. Extract standard claims from the validated principal
            var email =
                principal.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                ?? principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            var name = (principal.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? email) ?? string.Empty;

            // NameIdentifier (NameID) is usually the robust unique subject identifier in SAML
            var subject = principal
                .FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)
                ?.Value;

            if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(email))
            {
                return BadRequest(new { error = _l["sso.missingClaims"] });
            }

            // 3. Dispatch the command to handle auto-linking and session creation
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            var authResult = await _mediator.Send(new AuthenticateExternalSamlUserCommand(
                ProviderId: id.Value,
                Subject: subject,
                Email: email,
                Name: name,
                IpAddress: ipAddress
            ));

            if (!authResult.IsSuccess)
            {
                if (authResult.Error.Code == "NO_LINKED_ACCOUNT")
                {
                    var errorUrl = string.IsNullOrEmpty(relayState) ? "/login" : relayState;
                    return Redirect($"{errorUrl}?error=no_linked_account_saml");
                }
                return BadRequest(new { error = authResult.Error.Message });
            }

            var result = authResult.Value;
            var subParams = "";
            if (result.Type == "admin")
            {
                if (result.SubscriptionStatus != null)
                    subParams += $"&subscription_status={Uri.EscapeDataString(result.SubscriptionStatus)}";
                if (result.GracePhase != null)
                    subParams += $"&grace_phase={Uri.EscapeDataString(result.GracePhase)}";
                if (result.EditionName != null)
                    subParams += $"&edition_name={Uri.EscapeDataString(result.EditionName)}";
            }

            var successUrl = string.IsNullOrEmpty(relayState)
                ? "/sso/saml/callback"
                : relayState;
            return Redirect(
                $"{successUrl}?access_token={result.AccessToken}&refresh_token={result.RefreshToken}&type={result.Type}{subParams}"
            );
        }
        catch (Exception)
        {
            var errorUrl = string.IsNullOrEmpty(relayState)
                ? (string.IsNullOrEmpty(Request.Form["RelayState"])
                    ? "/login"
                    : Request.Form["RelayState"].ToString())
                : relayState;
            return Redirect($"{errorUrl}?error=saml_callback_failed");
        }
    }
}
