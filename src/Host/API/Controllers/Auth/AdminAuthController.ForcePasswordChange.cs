using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Forced first-login password rotation endpoints for <see cref="AdminAuthController"/>.
/// </summary>
public sealed partial class AdminAuthController
{
    /// <summary>
    /// Completes a mandatory first-login password change for an administrator authenticated with
    /// <c>MustChangePassword = true</c> (<c>mcp=true</c>) without asking for the temporary password again,
    /// rotating session tokens in-place so the administrator stays logged in.
    /// </summary>
    /// <param name="request">Replacement password and confirmation payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Updated <see cref="TokenResponse"/> with <c>MustChangePassword = false</c>.</returns>
    [HttpPost("force-change-password")]
    [AdminOnly]
    [EnableRateLimiting("per-user")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ForceChangePassword(
        [FromBody] ForceChangePasswordRequest request,
        CancellationToken ct = default
    )
    {
        var cookieName = _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
        var refreshToken = !string.IsNullOrWhiteSpace(request.RefreshToken)
            ? request.RefreshToken
            : Request.Headers["X-Refresh-Token"].FirstOrDefault()
                ?? Request.Cookies[cookieName]
                ?? Request.Cookies["scr_refresh_token"];

        var command = new ForceChangePasswordCommand(
            request.NewPassword,
            request.ConfirmPassword,
            refreshToken,
            Request.Headers.UserAgent.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString()
        );

        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }
}
