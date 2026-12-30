using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Passkey;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// WebAuthn/FIDO2 passkey endpoints for passwordless authentication.
///
/// Registration Flow (requires existing JWT):
///   1. POST /registration/begin    → Get PublicKeyCredentialCreationOptions
///   2. POST /registration/complete → Submit attestation response, store credential
///
/// Authentication Flow (no JWT required — this IS login):
///   1. POST /authentication/begin  → Get PublicKeyCredentialRequestOptions
///   2. POST /authentication/verify → Submit assertion response, issue JWT
///
/// Management (requires JWT):
///   GET    /                       → List all passkeys
///   DELETE /{id}                   → Remove a passkey
///   PATCH  /{id}/name              → Rename a passkey
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/passkeys")]
[BelongsToModule("Auth")]
public sealed class PasskeyController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of <see cref="PasskeyController"/>.
    /// </summary>
    public PasskeyController(ISender mediator) => _mediator = mediator;

    // ═══════════════════════════════════════════════════════════════════════
    // Registration (Authenticated user)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Begin passkey registration. Returns options for navigator.credentials.create().
    /// </summary>
    [HttpPost("registration/begin")]
    [OperationalUserOnly]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(PasskeyRegistrationOptions), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> BeginRegistration(
        [FromBody] BeginPasskeyRegistrationRequest? body,
        [FromHeader(Name = "X-Sudo-Token")] string? sudoToken = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new BeginPasskeyRegistrationCommand(body?.DeviceName, body?.Mode, sudoToken),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Complete passkey registration. Verifies attestation and stores credential.
    /// </summary>
    [HttpPost("registration/complete")]
    [OperationalUserOnly]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(PasskeyRegistrationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CompleteRegistration(
        [FromBody] CompletePasskeyRegistrationRequest body,
        [FromHeader(Name = "X-Sudo-Token")] string? sudoToken = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CompletePasskeyRegistrationCommand(
                body.AttestationObjectBase64,
                body.ClientDataJsonBase64,
                body.DeviceName,
                body.Transports,
                body.ClientExtensionResults,
                body.ChallengeToken,
                body.AttestationMode,
                body.CredentialIdBase64,
                sudoToken
            ),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Authentication (Public — this is the login endpoint)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Begin passkey authentication. Returns options for navigator.credentials.get().
    /// </summary>
    [HttpPost("authentication/begin")]
    [AllowAnonymous]
    [EnableRateLimiting("passkey-auth")]
    [ProducesResponseType(typeof(PasskeyAuthenticationOptions), StatusCodes.Status200OK)]
    public async Task<IActionResult> BeginAuthentication(
        [FromBody] BeginPasskeyAuthenticationRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new BeginPasskeyAuthenticationCommand(body.Identifier, body.TenantId),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Verify passkey authentication. Issues JWT on success.
    /// Passkey authentication counts as AAL2+ (user verification),
    /// so TOTP 2FA is NOT additionally required.
    /// </summary>
    [HttpPost("authentication/verify")]
    [AllowAnonymous]
    [EnableRateLimiting("passkey-auth")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> VerifyAuthentication(
        [FromBody] VerifyPasskeyAuthenticationRequest body,
        CancellationToken ct
    )
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var result = await _mediator.Send(
            new VerifyPasskeyAuthenticationCommand(
                body.CredentialIdBase64,
                body.AuthenticatorDataBase64,
                body.ClientDataJsonBase64,
                body.SignatureBase64,
                body.UserHandleBase64,
                body.TenantId,
                body.DeviceInfo,
                ip,
                body.ClientExtensionResults,
                body.ChallengeToken,
                body.StaySignedIn
            ),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Step-up Biometric Sudo Mode
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Begin an authenticated Sudo passkey assertion ceremony strictly bound to the
    /// caller's operator identity and the <c>sudo</c> ceremony type.
    /// </summary>
    [HttpPost("sudo/begin")]
    [OperationalUserOnly]
    [EnableRateLimiting("passkey-auth")]
    [ProducesResponseType(typeof(PasskeyAuthenticationOptions), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> BeginSudoChallenge(CancellationToken ct)
    {
        var result = await _mediator.Send(
            new Identity.Application.Commands.Auth.BeginSudoPasskeyCommand(),
            ct
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Biometric Sudo Mode step-up verification.
    /// Re-authenticates the current user using WebAuthn user verification (biometrics)
    /// to issue a short-lived sudo mode authorization ticket.
    /// </summary>
    [HttpPost("sudo-verify")]
    [OperationalUserOnly]
    [EnableRateLimiting("passkey-auth")]
    [ProducesResponseType(typeof(SudoVerifyResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SudoVerify(
        [FromBody] BiometricSudoVerifyRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new BiometricSudoVerifyCommand(
                body.CredentialIdBase64,
                body.AuthenticatorDataBase64,
                body.ClientDataJsonBase64,
                body.SignatureBase64,
                body.ClientExtensionResults,
                body.ChallengeToken,
                body.UserHandleBase64
            ),
            ct
        );

        if (result.IsSuccess && HttpContext is not null)
        {
            Response.SetSudoCookie(HttpContext, result.Value.SudoToken, result.Value.ExpiresAt);
        }

        return this.ToIdempotentOkResult(result);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Management (Authenticated user)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// List all passkeys for the authenticated user.
    /// </summary>
    [HttpGet]
    [OperationalUserOnly]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(IReadOnlyList<PasskeyListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListPasskeys(CancellationToken ct)
    {
        var result = await _mediator.Send(new ListPasskeysQuery(), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Remove a passkey.
    /// </summary>
    [HttpDelete("{id}")]
    [OperationalUserOnly]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RemovePasskey(
        string id,
        [FromHeader(Name = "X-Sudo-Token")] string? sudoToken,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new RemovePasskeyCommand(id, sudoToken), ct);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Rename a passkey.
    /// </summary>
    [HttpPatch("{id}/name")]
    [OperationalUserOnly]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RenamePasskey(
        string id,
        [FromBody] RenamePasskeyRequest body,
        [FromHeader(Name = "X-Sudo-Token")] string? sudoToken,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new RenamePasskeyCommand(id, body.NewName, sudoToken),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }
}
