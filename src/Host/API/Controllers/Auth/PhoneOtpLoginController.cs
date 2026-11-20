using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Phone OTP login endpoints (passwordless via SMS).
///
/// Flow:
///   1. POST /request  → Resolve admin, send 6-digit OTP to registered phone (always 200, enumeration-safe,
///      identical body for every outcome).
///   2. POST /verify   → Verify OTP (single-use, attempt-capped), then either
///      - issue a session (same shape as password login),
///      - return <c>requiresWorkspaceSelection</c> + <c>availableWorkspaces</c> (OTP only peeked; call /verify again
///        with the chosen encrypted <c>tenantId</c> and the same code), or
///      - return <c>requires2FA</c> + <c>twoFactorPendingToken</c> (redeem via the 2FA verify endpoint, no password).
///
/// Rate limits: request = "phone-otp-send" (3 / 15 min per IP, SMS-bombing guard) + per-mailbox resend caps in
/// the OTP service; verify = "Login" policy + per-OTP attempt cap.
/// Phone must be registered on the admin account.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/phone-otp")]
[BelongsToModule("Auth")]
public sealed class PhoneOtpLoginController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of <see cref="PhoneOtpLoginController"/>.
    /// </summary>
    public PhoneOtpLoginController(ISender mediator) => _mediator = mediator;

    /// <summary>
    /// Request a phone OTP for login. Always returns 200 (enumeration-safe).
    /// </summary>
    [HttpPost("request")]
    [AllowAnonymous]
    [EnableRateLimiting("phone-otp-send")]
    [ProducesResponseType(typeof(PhoneOtpRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RequestOtp(
        [FromBody] RequestPhoneOtpLoginRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new RequestPhoneOtpLoginCommand(body.Identifier, body.TenantId),
            ct
        );

        // Always 200 with the uniform body — a failed pipeline step (e.g. validation) must not
        // become an oracle either.
        return result.IsSuccess
            ? this.ToIdempotentOkResult(result)
            : Ok(
                new PhoneOtpRequestResponse(
                    Sent: true,
                    MaskedPhone: null,
                    RetryAfterSeconds: RequestPhoneOtpLoginCommandHandler.RetryAfterSeconds,
                    Error: null
                )
            );
    }

    /// <summary>
    /// Verify phone OTP and issue tokens.
    /// </summary>
    [HttpPost("verify")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> VerifyOtp(
        [FromBody] VerifyPhoneOtpLoginRequest body,
        CancellationToken ct
    )
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new VerifyPhoneOtpLoginCommand(
                body.Identifier,
                body.Code,
                body.TenantId,
                body.DeviceInfo,
                ip,
                body.StaySignedIn,
                body.IsPlatformAdmin
            ),
            ct
        );

        // CookieAuthMiddleware moves refreshToken into the httpOnly cookie and strips it from the body.
        return this.ToIdempotentOkResult(result);
    }
}
