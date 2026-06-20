
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.Admin;
using global::Identity.Application.Queries.Auth;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Authentication endpoints for Admin users
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/admin")]
[BelongsToModule("Auth")]
public class AdminAuthController : ControllerBase
{
    private readonly ISender _mediator;

    public AdminAuthController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Admin login
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] AdminLoginRequest request)
    {
        var command = new AdminLoginCommand(
            request.Identifier,
            request.Password,
            request.TenantId,
            request.DeviceInfo,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            request.IsPlatformAdmin
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : Unauthorized(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Refresh admin access token
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("token-refresh")]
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
            : Unauthorized(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Discover all tenants/workspaces associated with an email address.
    /// Public endpoint — used to power the workspace picker on the login page.
    /// Returns only display info (tenant name, code) — never passwords or tokens.
    /// </summary>
    [HttpPost("discover-workspaces")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(DiscoverWorkspacesResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> DiscoverWorkspaces(
        [FromBody] DiscoverWorkspacesRequest request
    )
    {
        var query = new DiscoverWorkspacesQuery(request.Email);
        var result = await _mediator.Send(query);
        // Always return 200 — never reveal whether the email exists
        return Ok(result.IsSuccess ? result.Value : new DiscoverWorkspacesResponse([], false));
    }

    /// <summary>
    /// Get current admin's profile
    /// </summary>
    [HttpGet("me")]
    [AdminOnly]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(AdminResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMe()
    {
        var query = new GetCurrentAdminQuery();
        var result = await _mediator.Send(query);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Unauthorized => Unauthorized(ErrorResponse.FromError(result.Error)),
                _ => NotFound(ErrorResponse.FromError(result.Error)),
            };
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Update current admin's own profile (self-service)
    /// </summary>
    [HttpPut("me")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateMyProfileRequest request)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new UpdateMyProfileCommand(
            id,
            request.FirstName,
            request.LastName,
            request.PhoneNumber
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Upload or replace current admin's profile avatar
    /// </summary>
    [HttpPost("me/avatar")]
    [AdminOnly]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(3 * 1024 * 1024)] // 3MB max request
    public async Task<IActionResult> UploadAvatar(IFormFile image)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        if (image == null || image.Length == 0)
            return BadRequest(new { error = "No image file provided" });

        await using var stream = image.OpenReadStream();
        var command = new UpdateAdminAvatarCommand(id, stream, image.FileName);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { imageUrl = result.Value })
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Remove current admin's profile avatar
    /// </summary>
    [HttpDelete("me/avatar")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveAvatar()
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new RemoveAdminAvatarCommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Admin logout (invalidate refresh token)
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request)
    {
        var command = new RevokeRefreshTokenCommand(request.RefreshToken);
        await _mediator.Send(command);
        return NoContent();
    }

    #region Session Management

    /// <summary>
    /// List all active sessions for current admin
    /// </summary>
    [HttpGet("sessions")]
    [AdminOnly]
    [ProducesResponseType(typeof(IReadOnlyList<ActiveSessionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSessions(
        [FromHeader(Name = "X-Refresh-Token")] string? currentToken = null,
        [FromServices] Microsoft.Extensions.Options.IOptions<Core.Application.Settings.BrandingSettings> brandingOptions = null!
    )
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var cookieName = brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
        currentToken ??= Request.Cookies[cookieName];
        currentToken ??= Request.Cookies["scr_refresh_token"];

        var query = new GetMySessionsQuery(id, currentToken);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Revoke a specific session
    /// </summary>
    [HttpDelete("sessions/{tokenId}")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeSession(string tokenId)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new RevokeSessionCommand(id, tokenId);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Revoke all sessions except the current one
    /// </summary>
    [HttpPost("sessions/revoke-all")]
    [AdminOnly]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeAllSessions([FromBody] RefreshTokenRequest request)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new RevokeAllSessionsCommand(id, request.RefreshToken);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { revokedCount = result.Value })
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    #endregion

    #region Two-Factor Authentication (2FA)

    /// <summary>
    /// Enable 2FA - Returns QR code and backup codes
    /// </summary>
    [HttpPost("2fa/enable")]
    [AdminOnly]
    [ProducesResponseType(typeof(Enable2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Enable2FA()
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new Enable2FACommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Confirm 2FA setup by verifying code from authenticator app
    /// </summary>
    [HttpPost("2fa/confirm")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Confirm2FA([FromBody] Confirm2FARequest request)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new Confirm2FACommand(id, request.Code);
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
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Verify2FA([FromBody] Verify2FARequest request)
    {
        var command = new Verify2FACommand(request.Identifier, request.Password, request.Code, request.TenantId);

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : Unauthorized(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Disable 2FA for account
    /// </summary>
    [HttpPost("2fa/disable")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Disable2FA([FromBody] Disable2FARequest request)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new Disable2FACommand(id, request.Password, request.TwoFactorCode);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "2FA disabled successfully" })
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Regenerate 2FA backup codes (requires valid 2FA code)
    /// </summary>
    [HttpPost("2fa/backup-codes/regenerate")]
    [AdminOnly]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegenerateBackupCodes([FromBody] Verify2FARequest request)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new RegenerateBackupCodesCommand(id, request.Code);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { backupCodes = result.Value })
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    #endregion

    #region Security Activity Log

    /// <summary>
    /// Get security activity log for the current admin
    /// </summary>
    [HttpGet("security-log")]
    [AdminOnly]
    [ProducesResponseType(typeof(IReadOnlyList<SecurityLogEntry>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSecurityLog(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50
    )
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        pageSize = Math.Min(pageSize, 100);
        var query = new GetMySecurityLogQuery(id, pageSize, page);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    #endregion

    #region Impersonation

    /// <summary>
    /// Impersonate an admin.
    /// Returns TokenResponse so CookieAuthMiddleware sets the httpOnly refresh token cookie.
    /// This replaces the old /api/v1/Admins/{id}/impersonate endpoint that was outside the auth prefix.
    /// </summary>
    [HttpPost("impersonate/{id}")]
    [AdminOnly]
    [PermissionRequired("admins.impersonate")]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Impersonate(string id)
    {
        var command = new global::Identity.Application.Commands.Admin.ImpersonateAdminCommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Stop impersonation and restore the original admin session.
    /// The current refresh token's ImpersonatorAdminId is used to identify the original admin.
    /// Returns new TokenResponse for the original admin.
    /// </summary>
    [HttpPost("stop-impersonation")]
    [AdminOnly]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> StopImpersonation([FromBody] RefreshTokenRequest request)
    {
        var command = new global::Identity.Application.Commands.Admin.StopImpersonationCommand(
            request.RefreshToken
        );
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Unauthorized => Unauthorized(ErrorResponse.FromError(result.Error)),
                _ => BadRequest(ErrorResponse.FromError(result.Error)),
            };
        }

        return Ok(result.Value);
    }

    #endregion

    #region External Account Linking

    /// <summary>
    /// List all external accounts linked to the current admin
    /// </summary>
    [HttpGet("external-logins")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetExternalLogins(
        [FromServices] global::Identity.Domain.Interfaces.IExternalLoginRepository externalLoginRepo
    )
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var logins = await externalLoginRepo.GetByAdminIdAsync(id);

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
    /// Link an external identity provider to the current admin account.
    /// Called after a successful OIDC callback with the external user info.
    /// </summary>
    [HttpPost("external-logins/link")]
    [AdminOnly]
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
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        // Verify identity provider exists
        var idp = await idpRepo.GetByIdAsync(request.IdentityProviderId);
        if (idp == null)
            return BadRequest(new { error = "Identity provider not found" });

        if (!idp.EnabledForAdmins)
            return BadRequest(
                new { error = "This identity provider is not enabled for admin accounts" }
            );

        // Check if this external identity is already linked to another account
        var existing = await externalLoginRepo.GetByProviderAsync(
            request.ProviderName,
            request.ProviderKey
        );
        if (existing != null)
        {
            if (existing.AdminId == id)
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
            AdminId = id,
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
    /// Unlink an external identity provider from the current admin account
    /// </summary>
    [HttpDelete("external-logins/{externalLoginId}")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlinkExternalAccount(
        Guid externalLoginId,
        [FromServices] global::Identity.Domain.Interfaces.IExternalLoginRepository externalLoginRepo,
        [FromServices] global::Identity.Application.Abstractions.IIdentityUnitOfWork unitOfWork
    )
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var login = await externalLoginRepo.GetByIdAsync(externalLoginId);
        if (login == null || login.AdminId != id)
            return NotFound(new { error = "External login not found or does not belong to you" });

        externalLoginRepo.Delete(login);
        await unitOfWork.SaveChangesAsync();

        return NoContent();
    }

    #endregion

    #region Admin Password Reset

    /// <summary>
    /// Request password reset for an Admin account via email OTP.
    /// Targets the Admins table — separate from /auth/user/request-password-reset.
    /// </summary>
    [HttpPost("request-password-reset")]
    [AllowAnonymous]
    [EnableRateLimiting("password-reset")]
    [ProducesResponseType(typeof(OtpSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RequestPasswordReset(
        [FromBody] AdminPasswordResetRequest request
    )
    {
        var command = new AdminRequestPasswordResetCommand(
            request.Email,
            request.TenantId,
            request.Method ?? "otp"
        );
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return BadRequest(ErrorResponse.FromError(result.Error));

        var response = result.Value;
        if (!response.Sent)
        {
            Response.Headers.RetryAfter = response.RetryAfterSeconds?.ToString();
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new ErrorResponse(
                    StatusCodes.Status429TooManyRequests,
                    Core.Application.Localization.ErrorCodes.RateLimitExceeded,
                    $"Too many requests. Retry after {response.RetryAfterSeconds}s"
                )
            );
        }

        return Accepted(response);
    }

    /// <summary>
    /// Verify OTP code during admin password reset (step 2 of 3).
    /// Returns the workspaces associated with the email so the user can pick which one to reset.
    /// Does NOT consume the OTP — the final reset step does that.
    /// </summary>
    [HttpPost("verify-reset-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(AdminVerifyOtpResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyResetOtp([FromBody] AdminVerifyResetOtpRequest request)
    {
        var command = new AdminVerifyResetOtpCommand(request.Email, request.Code);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Reset Admin password using OTP code.
    /// Targets the Admins table — separate from /auth/user/reset-password.
    /// </summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword([FromBody] AdminResetPasswordRequest request)
    {
        var code = !string.IsNullOrEmpty(request.Code) ? request.Code : request.Otp;
        if (string.IsNullOrEmpty(code))
        {
            ModelState.AddModelError("Code", "The Code or Otp field is required.");
            return ValidationProblem(ModelState);
        }

        var command = new AdminResetPasswordWithOtpCommand(
            request.Email,
            code,
            request.NewPassword,
            request.TenantIds
        );
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : BadRequest(ErrorResponse.FromError(result.Error));
    }

    #endregion
}

// ─── External Linking DTOs ───────────────────────────────

public record LinkExternalAccountRequest(
    Guid IdentityProviderId,
    string ProviderName,
    string ProviderKey,
    string? Email,
    string? DisplayName
);

// ─── Admin Password Reset DTOs ────────────────────────────

/// <summary>Request to send a password reset OTP email or magic link to an admin.</summary>
public record AdminPasswordResetRequest(string Email, string? TenantId = null, string? Method = "otp");

/// <summary>Request to verify OTP code during admin password reset.</summary>
public record AdminVerifyResetOtpRequest(string Email, string Code);

/// <summary>
/// Request to reset admin password using OTP code.
/// TenantIds (encrypted): null/empty resets all workspaces; populated resets selected workspaces only.
/// </summary>
public record AdminResetPasswordRequest(string Email, string? Code, string NewPassword, string[]? TenantIds = null, string? Otp = null);

// ─── Workspace Discovery DTOs ─────────────────────────────

/// <summary>Request to discover workspaces for a given email address.</summary>
public record DiscoverWorkspacesRequest(string Email);
