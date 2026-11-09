using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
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
public class PasskeyController : ControllerBase
{
    private readonly ISender _mediator;

    public PasskeyController(ISender mediator) => _mediator = mediator;

    // ═══════════════════════════════════════════════════════════════════════
    // Registration (Authenticated admin)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Begin passkey registration. Returns options for navigator.credentials.create().
    /// </summary>
    [HttpPost("registration/begin")]
    [Authorize]
    [ProducesResponseType(typeof(PasskeyRegistrationOptions), StatusCodes.Status200OK)]
    public async Task<IActionResult> BeginRegistration(
        [FromBody] BeginPasskeyRegistrationRequest? body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new BeginPasskeyRegistrationCommand(body?.DeviceName),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Complete passkey registration. Verifies attestation and stores credential.
    /// </summary>
    [HttpPost("registration/complete")]
    [Authorize]
    [ProducesResponseType(typeof(PasskeyRegistrationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CompleteRegistration(
        [FromBody] CompletePasskeyRegistrationRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new CompletePasskeyRegistrationCommand(
                body.AttestationObjectBase64,
                body.ClientDataJsonBase64,
                body.DeviceName,
                body.Transports,
                body.ClientExtensionResults
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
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

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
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
                body.ClientExtensionResults
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Step-up Biometric Sudo Mode
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Biometric Sudo Mode step-up verification.
    /// Re-authenticates the current user using WebAuthn user verification (biometrics)
    /// to issue a short-lived sudo mode authorization ticket.
    /// </summary>
    [HttpPost("sudo-verify")]
    [HttpPost("/api/v{version:apiVersion}/auth/me/sudo-verify")]
    [Authorize]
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
                body.ClientExtensionResults
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Management (Authenticated admin)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// List all passkeys for the authenticated admin.
    /// </summary>
    [HttpGet]
    [Authorize]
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
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemovePasskey(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new RemovePasskeyCommand(id), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok();
    }

    /// <summary>
    /// Rename a passkey.
    /// </summary>
    [HttpPatch("{id}/name")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RenamePasskey(
        Guid id,
        [FromBody] RenamePasskeyRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new RenamePasskeyCommand(id, body.NewName), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok();
    }
}
