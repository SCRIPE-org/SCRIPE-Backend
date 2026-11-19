using System.Security.Claims;
using API.Extensions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="AdminAuthController"/> covering external logins, password reset, and workspace discovery.
/// </summary>
public sealed partial class AdminAuthController
{
    #region External Account Linking

    /// <summary>
    /// List all external accounts linked to the current admin.
    /// </summary>
    [HttpGet("external-logins")]
    [AdminOnly]
    [ProducesResponseType(typeof(IReadOnlyList<ExternalLoginItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetExternalLogins(CancellationToken ct = default)
    {
        var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var result = await _mediator.Send(new GetAdminExternalLoginsQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Starts a Sudo-gated federated link flow (OIDC / OAuth2 / SAML) for the current admin.
    /// The IdP callback binds the external subject to a server-signed <c>purpose = link</c> state
    /// ticket carrying the caller's AdminId and TenantId; the client can never assert an identity.
    /// </summary>
    [HttpPost("external-logins/initiate-link")]
    [AdminOnly]
    [EnableRateLimiting("per-user")]
    [ProducesResponseType(typeof(InitiateExternalLinkResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> InitiateExternalLink(
        [FromBody] InitiateExternalLinkRequest request,
        CancellationToken ct = default
    )
    {
        var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out _))
            return Unauthorized();

        var defaultCallback = $"{Request.Scheme}://{Request.Host}/api/v1/auth/oidc/callback";
        var result = await _mediator.Send(
            new InitiateAdminExternalLoginLinkCommand(
                request.IdentityProviderId,
                request.RedirectUri,
                defaultCallback
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// REMOVED: raw email / ProviderKey linking was an unverified identity-injection vector
    /// (a caller could claim any external subject). Use <c>external-logins/initiate-link</c>.
    /// </summary>
    [HttpPost("external-logins/link")]
    [AdminOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public IActionResult LinkExternalAccountRemoved() =>
        StatusCode(
            StatusCodes.Status410Gone,
            new ErrorResponse(
                StatusCodes.Status410Gone,
                "Gone",
                "Direct external-account linking has been removed. Use POST external-logins/initiate-link (Sudo required)."
            )
        );

    /// <summary>
    /// Unlink an external identity provider from the current admin account (Sudo-gated; refused when it
    /// is the account's only remaining sign-in method).
    /// </summary>
    [HttpDelete("external-logins/{externalLoginId}")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlinkExternalAccount(
        Guid externalLoginId,
        CancellationToken ct = default
    )
    {
        var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var result = await _mediator.Send(
            new UnlinkAdminExternalAccountCommand(id, externalLoginId),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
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
            return this.ErrorResult(result.Error);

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
    /// Verify OTP code during admin password reset (step 2 of 3).
    /// Returns the workspaces associated with the email so the user can pick which one to reset.
    /// Does NOT consume the OTP — the final reset step does that.
    /// </summary>
    [HttpPost("verify-reset-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(AdminVerifyOtpResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> VerifyResetOtp([FromBody] AdminVerifyResetOtpRequest request)
    {
        var command = new AdminVerifyResetOtpCommand(request.Email, request.Code);
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Reset Admin password using OTP code.
    /// Targets the Admins table — separate from /auth/user/reset-password.
    /// </summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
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

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    #endregion
}
