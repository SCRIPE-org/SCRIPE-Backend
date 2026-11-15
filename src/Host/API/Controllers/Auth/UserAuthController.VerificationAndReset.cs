using API.Extensions;
using Core.Application.Common;
using Core.Application.Localization;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.User;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="UserAuthController"/> covering email/phone verification, password recovery, and password changes.
/// </summary>
public sealed partial class UserAuthController
{
    /// <summary>
    /// Verify email address with OTP code.
    /// </summary>
    [HttpPost("verify-email")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request)
    {
        var command = new VerifyEmailCommand(request.Email, request.Code);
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
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyPhone([FromBody] VerifyPhoneRequest request)
    {
        var command = new VerifyPhoneCommand(request.PhoneNumber, request.Code);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(result, new { message = "Phone verified successfully" });
    }

    /// <summary>
    /// Send/resend email verification OTP.
    /// </summary>
    [HttpPost("send-email-verification")]
    [HttpPost("resend-email-verification")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SendEmailVerification(
        [FromBody] SendEmailVerificationRequest request
    )
    {
        var command = new SendEmailVerificationCommand(request.Email);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var response = result.Value;
        if (!response.Sent)
        {
            Response.Headers.RetryAfter = response.RetryAfterSeconds?.ToString();
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new ErrorResponse(
                    StatusCodes.Status429TooManyRequests,
                    ErrorCodes.RateLimitExceeded,
                    $"Too many requests. Retry after {response.RetryAfterSeconds}s"
                )
            );
        }

        return Accepted(response);
    }

    /// <summary>
    /// Send/resend phone verification OTP.
    /// </summary>
    [HttpPost("send-phone-verification")]
    [HttpPost("resend-phone-verification")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SendPhoneVerification(
        [FromBody] SendPhoneVerificationRequest request
    )
    {
        var command = new SendPhoneVerificationCommand(request.PhoneNumber);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var response = result.Value;
        if (!response.Sent)
        {
            Response.Headers.RetryAfter = response.RetryAfterSeconds?.ToString();
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new ErrorResponse(
                    StatusCodes.Status429TooManyRequests,
                    ErrorCodes.RateLimitExceeded,
                    $"Too many requests. Retry after {response.RetryAfterSeconds}s"
                )
            );
        }

        return Accepted(response);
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
        var command = new RequestPasswordResetCommand(request.Email);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var response = result.Value;
        if (!response.Sent)
        {
            Response.Headers.RetryAfter = response.RetryAfterSeconds?.ToString();
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new ErrorResponse(
                    StatusCodes.Status429TooManyRequests,
                    ErrorCodes.RateLimitExceeded,
                    $"Too many requests. Retry after {response.RetryAfterSeconds}s"
                )
            );
        }

        return Accepted(response);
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
        var command = new ResetPasswordWithOtpCommand(
            request.Email,
            request.Code,
            request.NewPassword
        );
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
