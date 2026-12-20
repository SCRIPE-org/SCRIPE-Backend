using API.Extensions;
using Core.Application.Common;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="CustomerAccountAuthController"/> covering email/phone verification, password recovery, and password changes.
/// </summary>
public sealed partial class CustomerAccountAuthController
{
    private static readonly OtpSendResponse UniformAcceptedOtpResponse = new(true, null, null);

    private (string? TenantId, string? TenantCode) ResolveExplicitTenantHints(
        string? bodyTenantId,
        string? bodyTenantCode
    ) =>
        (
            bodyTenantId
                ?? Request?.Query["tenantId"].FirstOrDefault()
                ?? Request?.Headers["X-Tenant-Context"].FirstOrDefault(),
            bodyTenantCode
                ?? Request?.Query["tenantCode"].FirstOrDefault()
                ?? Request?.Headers["X-Tenant-Code"].FirstOrDefault()
        );

    /// <summary>
    /// Verify email address with OTP code.
    /// </summary>
    [HttpPost("verify-email")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request)
    {
        var (tenantId, tenantCode) = ResolveExplicitTenantHints(
            request.TenantId,
            request.TenantCode
        );
        var command = new VerifyEmailCommand(request.Email, request.Code, tenantId, tenantCode);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(result, new { message = "Email verified successfully" });
    }

    /// <summary>
    /// Verify phone number with OTP code.
    /// </summary>
    [HttpPost("verify-phone")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> VerifyPhone([FromBody] VerifyPhoneRequest request)
    {
        var (tenantId, tenantCode) = ResolveExplicitTenantHints(
            request.TenantId,
            request.TenantCode
        );
        var command = new VerifyPhoneCommand(
            request.PhoneNumber,
            request.Code,
            tenantId,
            tenantCode
        );
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(result, new { message = "Phone verified successfully" });
    }

    /// <summary>
    /// Send/resend email verification OTP. Always returns a uniform 202 Accepted response to prevent
    /// email/account enumeration; IP-level rate limiting is enforced by the <c>password-reset</c> policy.
    /// </summary>
    [HttpPost("send-email-verification")]
    [HttpPost("resend-email-verification")]
    [AllowAnonymous]
    [EnableRateLimiting("password-reset")]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SendEmailVerification(
        [FromBody] SendEmailVerificationRequest request
    )
    {
        var (tenantId, tenantCode) = ResolveExplicitTenantHints(
            request.TenantId,
            request.TenantCode
        );
        var command = new SendEmailVerificationCommand(request.Email, tenantId, tenantCode);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Accepted(UniformAcceptedOtpResponse);
    }

    /// <summary>
    /// Send/resend phone verification OTP. Always returns a uniform 202 Accepted response to prevent
    /// phone/account enumeration; IP-level SMS pumping protection is enforced by the <c>phone-otp-send</c> policy.
    /// </summary>
    [HttpPost("send-phone-verification")]
    [HttpPost("resend-phone-verification")]
    [AllowAnonymous]
    [EnableRateLimiting("phone-otp-send")]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SendPhoneVerification(
        [FromBody] SendPhoneVerificationRequest request
    )
    {
        var (tenantId, tenantCode) = ResolveExplicitTenantHints(
            request.TenantId,
            request.TenantCode
        );
        var command = new SendPhoneVerificationCommand(request.PhoneNumber, tenantId, tenantCode);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Accepted(UniformAcceptedOtpResponse);
    }

    /// <summary>
    /// Resolve effective password policy rules for mobile/user recovery or signup forms.
    /// Falls back safely to system policy defaults when tenant hints are absent, invalid, or inactive.
    /// </summary>
    [HttpGet("password-policy")]
    [AllowAnonymous]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(PasswordPolicyDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPasswordPolicy(
        [FromQuery] string? tenantId = null,
        [FromQuery] string? tenantCode = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetPublicPasswordPolicyQuery(tenantId, tenantCode),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Request password reset via email OTP.
    /// </summary>
    [HttpPost("request-password-reset")]
    [AllowAnonymous]
    [EnableRateLimiting("password-reset")]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RequestPasswordReset(
        [FromBody] RequestPasswordResetRequest request
    )
    {
        var (tenantId, tenantCode) = ResolveExplicitTenantHints(
            request.TenantId,
            request.TenantCode
        );
        var command = new RequestPasswordResetCommand(request.Email, tenantId, tenantCode);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Accepted(UniformAcceptedOtpResponse);
    }

    /// <summary>
    /// Reset password using OTP code.
    /// </summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("password-reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordWithOtpRequest request)
    {
        var (tenantId, tenantCode) = ResolveExplicitTenantHints(
            request.TenantId,
            request.TenantCode
        );
        var command = new ResetPasswordWithOtpCommand(
            request.Email,
            request.Code,
            request.NewPassword,
            tenantId,
            tenantCode
        );
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
