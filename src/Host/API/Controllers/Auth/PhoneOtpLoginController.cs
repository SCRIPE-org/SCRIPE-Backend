using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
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
///   1. POST /request  → Resolve admin, send 6-digit OTP to registered phone
///   2. POST /verify   → Verify OTP, issue JWT (same shape as password login)
///
/// Rate limits: Login policy (10/5min).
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
    public async Task<IActionResult> RequestOtp(
        [FromBody] RequestPhoneOtpLoginRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new RequestPhoneOtpLoginCommand(body.Identifier, body.TenantId),
            ct
        );

        // Always 200 — enumeration-safe
        return result.IsSuccess ? this.ToIdempotentOkResult(result) : Ok(result.Value);
    }

    /// <summary>
    /// Verify phone OTP and issue tokens.
    /// </summary>
    [HttpPost("verify")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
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
                ip
            ),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }
}
