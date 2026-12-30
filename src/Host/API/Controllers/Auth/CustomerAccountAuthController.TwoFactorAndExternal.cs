using System.Security.Claims;
using API.Extensions;
using Core.Application.Common;
using Core.Application.Localization;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.CustomerAccount;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.CustomerAccount;
using global::Identity.Application.Queries.Auth;
using global::Identity.Application.Queries.CustomerAccount;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="CustomerAccountAuthController"/> covering 2FA management and linked external login providers.
/// </summary>
public sealed partial class CustomerAccountAuthController
{
    #region Two-Factor Authentication (2FA)

    /// <summary>
    /// Enable 2FA — returns QR code and backup codes.
    /// </summary>
    [HttpPost("2fa/enable")]
    [Core.Application.Authorization.CustomerAccountOnly]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(Enable2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Enable2FA()
    {
        var customerAccountId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(customerAccountId) || !Guid.TryParse(customerAccountId, out var id))
            return this.UnauthorizedError("Unauthorized", ErrorCodes.NotAuthenticated);

        var command = new EnableCustomerAccount2FACommand(id);
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Confirm 2FA setup by verifying code from authenticator app.
    /// </summary>
    [HttpPost("2fa/confirm")]
    [Core.Application.Authorization.CustomerAccountOnly]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Confirm2FA([FromBody] Confirm2FARequest request)
    {
        var customerAccountId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(customerAccountId) || !Guid.TryParse(customerAccountId, out var id))
            return this.UnauthorizedError("Unauthorized", ErrorCodes.NotAuthenticated);

        var command = new ConfirmCustomerAccount2FACommand(id, request.Code);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(
            result,
            new { message = "2FA enabled successfully", refreshRequired = true }
        );
    }

    /// <summary>
    /// Verify 2FA code during login (supports both password + code and passwordless pending-ticket + code).
    /// </summary>
    [HttpPost("2fa/verify")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Verify2FA([FromBody] Verify2FARequest request)
    {
        var command = new VerifyCustomerAccount2FACommand(
            request.Identifier ?? string.Empty,
            request.Password,
            request.Code,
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
    [Core.Application.Authorization.CustomerAccountOnly]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Disable2FA([FromBody] Disable2FARequest request)
    {
        var customerAccountId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(customerAccountId) || !Guid.TryParse(customerAccountId, out var id))
            return this.UnauthorizedError("Unauthorized", ErrorCodes.NotAuthenticated);

        var command = new DisableCustomerAccount2FACommand(
            id,
            request.Password,
            request.TwoFactorCode
        );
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
    [Core.Application.Authorization.CustomerAccountOnly]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(IReadOnlyList<ExternalLoginItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetExternalLogins(CancellationToken ct = default)
    {
        var customerAccountId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(customerAccountId) || !Guid.TryParse(customerAccountId, out var id))
            return Unauthorized();

        var result = await _mediator.Send(new GetCustomerAccountExternalLoginsQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// REMOVED: raw ProviderKey/email linking let a user pre-claim any external subject
    /// (link DoS / account confusion). External accounts are now linked only through the
    /// federated sign-in callback.
    /// </summary>
    [HttpPost("external-logins/link")]
    [Core.Application.Authorization.CustomerAccountOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public IActionResult LinkExternalAccountRemoved() =>
        StatusCode(
            StatusCodes.Status410Gone,
            new ErrorResponse(
                StatusCodes.Status410Gone,
                "Gone",
                "Direct external-account linking has been removed. Sign in with the provider to link it."
            )
        );

    /// <summary>
    /// Unlink an external identity provider from the current user account.
    /// </summary>
    [HttpDelete("external-logins/{externalLoginId}")]
    [Core.Application.Authorization.CustomerAccountOnly]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlinkExternalAccount(
        Guid externalLoginId,
        CancellationToken ct = default
    )
    {
        var customerAccountId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(customerAccountId) || !Guid.TryParse(customerAccountId, out var id))
            return Unauthorized();

        var result = await _mediator.Send(
            new UnlinkCustomerAccountExternalAccountCommand(id, externalLoginId),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    #endregion
}
