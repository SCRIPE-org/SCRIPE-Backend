using System.Security.Claims;
using API.Extensions;
using Core.Application.Common;
using Core.Application.Localization;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.User;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.User;
using global::Identity.Application.Queries.Auth;
using global::Identity.Application.Queries.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="UserAuthController"/> covering 2FA management and linked external login providers.
/// </summary>
public sealed partial class UserAuthController
{
    #region Two-Factor Authentication (2FA)

    /// <summary>
    /// Enable 2FA — returns QR code and backup codes.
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
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return this.UnauthorizedError("Unauthorized", ErrorCodes.NotAuthenticated);

        var command = new EnableUser2FACommand(id);
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Confirm 2FA setup by verifying code from authenticator app.
    /// </summary>
    [HttpPost("2fa/confirm")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Confirm2FA([FromBody] Confirm2FARequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return this.UnauthorizedError("Unauthorized", ErrorCodes.NotAuthenticated);

        var command = new ConfirmUser2FACommand(id, request.Code);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(result, new { message = "2FA enabled successfully" });
    }

    /// <summary>
    /// Verify 2FA code during login.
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

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Disable 2FA for account.
    /// </summary>
    [HttpPost("2fa/disable")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Disable2FA([FromBody] Disable2FARequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return this.UnauthorizedError("Unauthorized", ErrorCodes.NotAuthenticated);

        var command = new DisableUser2FACommand(id, request.Password);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(result, new { message = "2FA disabled successfully" });
    }

    #endregion

    #region External Account Linking

    /// <summary>
    /// List all external accounts linked to the current user.
    /// </summary>
    [HttpGet("external-logins")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<ExternalLoginItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetExternalLogins(CancellationToken ct = default)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var result = await _mediator.Send(new GetUserExternalLoginsQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Link an external identity provider to the current user account.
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
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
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
    /// Unlink an external identity provider from the current user account.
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
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var id))
            return Unauthorized();

        var result = await _mediator.Send(
            new UnlinkUserExternalAccountCommand(id, externalLoginId),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    #endregion
}
