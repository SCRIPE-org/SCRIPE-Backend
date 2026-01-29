using Identity.Application.Commands.Auth;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
using Identity.Application.Queries.User;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Authentication endpoints for regular Users (clients)
/// </summary>
[ApiController]
[Route("api/auth/user")]
public class UserAuthController : ControllerBase
{
    private readonly IMediator _mediator;

    public UserAuthController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// User login
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var command = new UserLoginCommand(
            request.Username,
            request.Password,
            request.DeviceInfo,
            HttpContext.Connection.RemoteIpAddress?.ToString()
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : Unauthorized(new { error = result.Error.Message });
    }

    /// <summary>
    /// External provider login (Google, Facebook, Apple, Microsoft)
    /// </summary>
    [HttpPost("login/{provider}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExternalLogin(
        string provider,
        [FromBody] ExternalLoginRequest request
    )
    {
        var command = new ExternalLoginCommand(
            provider,
            request.Token,
            request.DeviceInfo,
            HttpContext.Connection.RemoteIpAddress?.ToString()
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : Unauthorized(new { error = result.Error.Message });
    }

    /// <summary>
    /// User registration
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var command = new RegisterUserCommand(
            request.Username,
            request.Password,
            request.Email,
            request.PhoneNumber
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Conflict => Conflict(
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created("/api/auth/user/me", result.Value);
    }

    /// <summary>
    /// Verify email address with OTP code
    /// </summary>
    [HttpPost("verify-email")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request)
    {
        var command = new VerifyEmailCommand(request.Email, request.Code);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "Email verified successfully" })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Verify phone number with OTP code
    /// </summary>
    [HttpPost("verify-phone")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyPhone([FromBody] VerifyPhoneRequest request)
    {
        var command = new VerifyPhoneCommand(request.PhoneNumber, request.Code);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "Phone verified successfully" })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Send/resend email verification OTP
    /// </summary>
    [HttpPost("send-email-verification")]
    [HttpPost("resend-email-verification")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SendEmailVerification(
        [FromBody] SendEmailVerificationRequest request
    )
    {
        var command = new SendEmailVerificationCommand(request.Email);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return BadRequest(new { error = result.Error.Message });
        }

        var response = result.Value;
        if (!response.Sent)
        {
            Response.Headers.RetryAfter = response.RetryAfterSeconds?.ToString();
            return StatusCode(StatusCodes.Status429TooManyRequests, response);
        }

        return Accepted(response);
    }

    /// <summary>
    /// Send/resend phone verification OTP
    /// </summary>
    [HttpPost("send-phone-verification")]
    [HttpPost("resend-phone-verification")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SendPhoneVerification(
        [FromBody] SendPhoneVerificationRequest request
    )
    {
        var command = new SendPhoneVerificationCommand(request.PhoneNumber);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return BadRequest(new { error = result.Error.Message });
        }

        var response = result.Value;
        if (!response.Sent)
        {
            Response.Headers.RetryAfter = response.RetryAfterSeconds?.ToString();
            return StatusCode(StatusCodes.Status429TooManyRequests, response);
        }

        return Accepted(response);
    }

    /// <summary>
    /// Request password reset via email OTP
    /// </summary>
    [HttpPost("request-password-reset")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RequestPasswordReset(
        [FromBody] RequestPasswordResetRequest request
    )
    {
        var command = new RequestPasswordResetCommand(request.Email);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return BadRequest(new { error = result.Error.Message });
        }

        var response = result.Value;
        if (!response.Sent)
        {
            Response.Headers.RetryAfter = response.RetryAfterSeconds?.ToString();
            return StatusCode(StatusCodes.Status429TooManyRequests, response);
        }

        return Accepted(response);
    }

    /// <summary>
    /// Reset password using OTP code
    /// </summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordWithOtpRequest request)
    {
        var command = new ResetPasswordWithOtpCommand(
            request.Email,
            request.Code,
            request.NewPassword
        );
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Refresh user access token
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        var command = new RefreshTokenCommand(
            request.RefreshToken,
            Request.Headers.UserAgent.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString()
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : Unauthorized(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get current user's profile
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMe()
    {
        var query = new GetCurrentUserQuery();
        var result = await _mediator.Send(query);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Unauthorized => Unauthorized(
                    new { error = result.Error.Message }
                ),
                _ => NotFound(new { error = result.Error.Message }),
            };
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// User logout (invalidate refresh token)
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request)
    {
        var command = new RevokeRefreshTokenCommand(request.RefreshToken);
        await _mediator.Send(command);
        return NoContent();
    }
}
