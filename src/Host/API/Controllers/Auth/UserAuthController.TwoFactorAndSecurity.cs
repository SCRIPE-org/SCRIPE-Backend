using System.Security.Claims;
using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.Auth;
using global::Identity.Application.Queries.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="UserAuthController"/> covering 2FA, security logs, and impersonation controls.
/// </summary>
public sealed partial class UserAuthController
{
    #region Two-Factor Authentication (2FA)

    /// <summary>
    /// Enable 2FA — returns QR code and backup codes.
    /// </summary>
    [HttpPost("2fa/enable")]
    [OperationalUserOnly]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(Enable2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Enable2FA()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var command = new Enable2FACommand(id);
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Confirm 2FA setup by verifying code from authenticator app.
    /// </summary>
    [HttpPost("2fa/confirm")]
    [OperationalUserOnly]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Confirm2FA([FromBody] Confirm2FARequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var command = new Confirm2FACommand(id, request.Code);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(
            result,
            new { message = "2FA enabled successfully", refreshRequired = true }
        );
    }

    /// <summary>
    /// Verify 2FA code during login.
    /// </summary>
    [HttpPost("2fa/verify")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(Verify2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Verify2FA([FromBody] Verify2FARequest request)
    {
        var command = new Verify2FACommand(
            request.Identifier ?? string.Empty,
            request.Password,
            request.Code,
            request.TenantId,
            request.TwoFactorPendingToken,
            request.StaySignedIn,
            request.ReturnOrigin,
            request.ReturnPath,
            RequestOrigin: Request?.Headers.Origin.FirstOrDefault()
        );

        var result = await _mediator.Send(command);
        if (result.IsSuccess && result.Value.IsExternalSsoFlow && HttpContext is not null)
        {
            HttpContext.Items[API.Security.AuthLogoutScopeHelper.PreserveOidcSessionItemKey] = true;
        }

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Disable 2FA for account.
    /// </summary>
    [HttpPost("2fa/disable")]
    [OperationalUserOnly]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Disable2FA([FromBody] Disable2FARequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var command = new Disable2FACommand(id, request.Password, request.TwoFactorCode);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(result, new { message = "2FA disabled successfully" });
    }

    /// <summary>
    /// Regenerate 2FA backup codes (requires valid 2FA code).
    /// </summary>
    [HttpPost("2fa/backup-codes/regenerate")]
    [OperationalUserOnly]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegenerateBackupCodes([FromBody] Confirm2FARequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var command = new RegenerateBackupCodesCommand(id, request.Code);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(result, new { backupCodes = result.Value });
    }

    #endregion

    #region Security Activity Log

    /// <summary>
    /// Get security activity log for the current user.
    /// </summary>
    [HttpGet("security-log")]
    [OperationalUserOnly]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(IReadOnlyList<SecurityLogEntry>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSecurityLog(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50
    )
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetCurrentPrincipalSecurityLogQuery(id, pageSize, page);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    #endregion

    #region Impersonation

    /// <summary>
    /// Impersonate a user.
    /// Returns TokenResponse so CookieAuthMiddleware sets the httpOnly refresh token cookie.
    /// This replaces the old /api/v1/Users/{id}/impersonate endpoint that was outside the auth prefix.
    /// </summary>
    [HttpPost("impersonate/{id}")]
    [OperationalUserOnly]
    [PermissionRequired("users.impersonate")]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Impersonate(
        string id,
        [FromHeader(Name = "X-Sudo-Token")] string? sudoToken = null
    )
    {
        var command = new global::Identity.Application.Commands.User.ImpersonateUserCommand(
            id,
            sudoToken
        );
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Stop impersonation and restore the original user session.
    /// The current refresh token's ImpersonatorUserId is used to identify the original user.
    /// Returns new TokenResponse for the original user.
    /// </summary>
    [HttpPost("stop-impersonation")]
    [OperationalUserOnly]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> StopImpersonation([FromBody] RefreshTokenRequest request)
    {
        var command = new global::Identity.Application.Commands.User.StopImpersonationCommand(
            request.RefreshToken
        );
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    #endregion
}
