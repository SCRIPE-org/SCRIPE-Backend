using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.User;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.User;
using global::Identity.Application.Queries.User;
using MediatR;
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
    private readonly IMediator _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public UserAuthController(IMediator mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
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
            : Unauthorized(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// External provider login (Google, Facebook, Apple, Microsoft)
    /// </summary>
    [HttpPost("login/{provider}")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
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
            : Unauthorized(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// User registration
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        // Decrypt encrypted tenant ID from client
        Guid tenantId;
        try
        {
            tenantId = _idEncryption.Decrypt(request.TenantId);
        }
        catch
        {
            return BadRequest(new ErrorResponse(400, "INVALID_TENANT_ID", "Invalid tenant ID."));
        }

        var command = new RegisterUserCommand(
            request.Username,
            request.Password,
            request.Email,
            request.PhoneNumber,
            tenantId
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(ErrorResponse.FromError(result.Error)),
                _ => BadRequest(ErrorResponse.FromError(result.Error)),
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
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request)
    {
        var command = new VerifyEmailCommand(request.Email, request.Code);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "Email verified successfully" })
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Verify phone number with OTP code
    /// </summary>
    [HttpPost("verify-phone")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyPhone([FromBody] VerifyPhoneRequest request)
    {
        var command = new VerifyPhoneCommand(request.PhoneNumber, request.Code);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "Phone verified successfully" })
            : BadRequest(ErrorResponse.FromError(result.Error));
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
            return BadRequest(ErrorResponse.FromError(result.Error));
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
            return BadRequest(ErrorResponse.FromError(result.Error));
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
            return BadRequest(ErrorResponse.FromError(result.Error));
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
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordWithOtpRequest request)
    {
        var command = new ResetPasswordWithOtpCommand(
            request.Email,
            request.Code,
            request.NewPassword
        );
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Refresh user access token
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [DisableRateLimiting]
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
            : Unauthorized(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Get current user's profile
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMe()
    {
        var query = new GetCurrentUserQuery();
        var result = await _mediator.Send(query);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Unauthorized => Unauthorized(ErrorResponse.FromError(result.Error)),
                _ => NotFound(ErrorResponse.FromError(result.Error)),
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

    #region Two-Factor Authentication (2FA)

    /// <summary>
    /// Enable 2FA - Returns QR code and backup codes
    /// </summary>
    [HttpPost("2fa/enable")]
    [Authorize]
    [ProducesResponseType(typeof(Enable2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Enable2FA()
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized(
                new ErrorResponse(
                    StatusCodes.Status401Unauthorized,
                    ErrorCodes.NotAuthenticated,
                    "Unauthorized"
                )
            );

        var command = new EnableUser2FACommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Confirm 2FA setup by verifying code from authenticator app
    /// </summary>
    [HttpPost("2fa/confirm")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Confirm2FA([FromBody] Confirm2FARequest request)
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized(
                new ErrorResponse(
                    StatusCodes.Status401Unauthorized,
                    ErrorCodes.NotAuthenticated,
                    "Unauthorized"
                )
            );

        var command = new ConfirmUser2FACommand(id, request.Code);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "2FA enabled successfully" })
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Verify 2FA code during login
    /// </summary>
    [HttpPost("2fa/verify")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(Verify2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Verify2FA([FromBody] Verify2FARequest request)
    {
        var command = new VerifyUser2FACommand(request.Username, request.Password, request.Code);

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : Unauthorized(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Disable 2FA for account
    /// </summary>
    [HttpPost("2fa/disable")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Disable2FA([FromBody] Disable2FARequest request)
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized(
                new ErrorResponse(
                    StatusCodes.Status401Unauthorized,
                    ErrorCodes.NotAuthenticated,
                    "Unauthorized"
                )
            );

        var command = new DisableUser2FACommand(id, request.Password);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "2FA disabled successfully" })
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    #endregion

    #region External Account Linking

    /// <summary>
    /// List all external accounts linked to the current user
    /// </summary>
    [HttpGet("external-logins")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetExternalLogins(
        [FromServices] global::Identity.Domain.Interfaces.IExternalLoginRepository externalLoginRepo
    )
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var logins = await externalLoginRepo.GetByUserIdAsync(id);

        return Ok(
            logins.Select(el => new
            {
                el.Id,
                el.ProviderName,
                providerKey = el.ProviderKey,
                email = el.Email,
                displayName = el.DisplayName,
                el.LinkedAt,
                lastUsedAt = el.LastUsedAt,
            })
        );
    }

    /// <summary>
    /// Link an external identity provider to the current user account
    /// </summary>
    [HttpPost("external-logins/link")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> LinkExternalAccount(
        [FromBody] LinkExternalAccountRequest request,
        [FromServices] global::Identity.Domain.Interfaces.IExternalLoginRepository externalLoginRepo,
        [FromServices] global::Identity.Domain.Interfaces.IIdentityProviderRepository idpRepo,
        [FromServices] global::Identity.Application.Abstractions.IIdentityUnitOfWork unitOfWork
    )
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var idp = await idpRepo.GetByIdAsync(request.IdentityProviderId);
        if (idp == null)
            return BadRequest(new { error = "Identity provider not found" });

        if (!idp.EnabledForUsers)
            return BadRequest(
                new { error = "This identity provider is not enabled for user accounts" }
            );

        var existing = await externalLoginRepo.GetByProviderAsync(
            request.ProviderName,
            request.ProviderKey
        );
        if (existing != null)
        {
            if (existing.UserId == id)
                return Conflict(
                    new { error = "This external identity is already linked to your account" }
                );
            return Conflict(
                new { error = "This external identity is already linked to another account" }
            );
        }

        var externalLogin = new global::Identity.Domain.Entities.ExternalLogin
        {
            ProviderName = request.ProviderName,
            ProviderKey = request.ProviderKey,
            Email = request.Email,
            DisplayName = request.DisplayName,
            UserId = id,
            IdentityProviderId = request.IdentityProviderId,
            LinkedAt = DateTime.UtcNow,
        };

        await externalLoginRepo.AddAsync(externalLogin);
        await unitOfWork.SaveChangesAsync();

        return StatusCode(
            StatusCodes.Status201Created,
            new
            {
                externalLogin.Id,
                externalLogin.ProviderName,
                externalLogin.Email,
            }
        );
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
        [FromServices] global::Identity.Domain.Interfaces.IExternalLoginRepository externalLoginRepo,
        [FromServices] global::Identity.Application.Abstractions.IIdentityUnitOfWork unitOfWork
    )
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var login = await externalLoginRepo.GetByIdAsync(externalLoginId);
        if (login == null || login.UserId != id)
            return NotFound(new { error = "External login not found or does not belong to you" });

        externalLoginRepo.Delete(login);
        await unitOfWork.SaveChangesAsync();

        return NoContent();
    }

    #endregion
}
