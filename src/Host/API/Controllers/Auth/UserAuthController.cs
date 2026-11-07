
using API.Extensions;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.User;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.User;
using global::Identity.Application.Queries.Auth;
using global::Identity.Application.Queries.User;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Authentication endpoints for regular Users (clients)
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/user")]
[BelongsToModule("Auth")]
public class UserAuthController : ControllerBase
{
    private readonly ISender _mediator;

    public UserAuthController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// User login
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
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
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// External provider login (Google, Facebook, Apple, Microsoft)
    /// </summary>
    [HttpPost("login/{provider}")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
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
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// User registration — accepts the tenant's public code (not encrypted ID).
    /// The handler resolves the code to a tenant internally.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var command = new RegisterUserCommand(
            request.Username,
            request.Password,
            request.Email,
            request.PhoneNumber,
            request.TenantCode
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Created("/api/v1/Users/me", result.Value);
    }

    /// <summary>
    /// Verify email address with OTP code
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

        return result.IsSuccess
            ? Ok(new { message = "Email verified successfully" })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Verify phone number with OTP code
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

        return result.IsSuccess
            ? Ok(new { message = "Phone verified successfully" })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Send/resend email verification OTP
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
    /// Send/resend phone verification OTP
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
    /// Request password reset via email OTP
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
    /// Reset password using OTP code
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

    /// <summary>
    /// Refresh user access token
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("token-refresh")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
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
            : this.ErrorResult(result.Error);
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

    #region Two-Factor Authentication (2FA)

    /// <summary>
    /// Enable 2FA - Returns QR code and backup codes
    /// </summary>
    [HttpPost("2fa/enable")]
    [Authorize]
    [ProducesResponseType(typeof(Enable2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Enable2FA()
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return this.UnauthorizedError("Unauthorized", ErrorCodes.NotAuthenticated);

        var command = new EnableUser2FACommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Confirm 2FA setup by verifying code from authenticator app
    /// </summary>
    [HttpPost("2fa/confirm")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Confirm2FA([FromBody] Confirm2FARequest request)
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return this.UnauthorizedError("Unauthorized", ErrorCodes.NotAuthenticated);

        var command = new ConfirmUser2FACommand(id, request.Code);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "2FA enabled successfully" })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Verify 2FA code during login
    /// </summary>
    [HttpPost("2fa/verify")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(Verify2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Verify2FA([FromBody] Verify2FARequest request)
    {
        var command = new VerifyUser2FACommand(request.Identifier, request.Password, request.Code);

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Disable 2FA for account
    /// </summary>
    [HttpPost("2fa/disable")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Disable2FA([FromBody] Disable2FARequest request)
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return this.UnauthorizedError("Unauthorized", ErrorCodes.NotAuthenticated);

        var command = new DisableUser2FACommand(id, request.Password);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "2FA disabled successfully" })
            : this.ErrorResult(result.Error);
    }

    #endregion

    #region External Account Linking

    /// <summary>
    /// List all external accounts linked to the current user
    /// </summary>
    [HttpGet("external-logins")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<ExternalLoginItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetExternalLogins(CancellationToken ct = default)
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var result = await _mediator.Send(new GetUserExternalLoginsQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Link an external identity provider to the current user account
    /// </summary>
    [HttpPost("external-logins/link")]
    [Authorize]
    [ProducesResponseType(typeof(LinkedExternalLoginDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> LinkExternalAccount(
        [FromBody] LinkExternalAccountRequest request,
        CancellationToken ct = default
    )
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var result = await _mediator.Send(
            new LinkUserExternalAccountCommand(
                id,
                request.IdentityProviderId,
                request.ProviderName,
                request.ProviderKey,
                request.Email,
                request.DisplayName
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(result, string.Empty, result.Value);
    }

    /// <summary>
    /// Unlink an external identity provider from the current user account
    /// </summary>
    [HttpDelete("external-logins/{externalLoginId}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlinkExternalAccount(
        Guid externalLoginId,
        CancellationToken ct = default
    )
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var result = await _mediator.Send(new UnlinkUserExternalAccountCommand(id, externalLoginId), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    #endregion
}
