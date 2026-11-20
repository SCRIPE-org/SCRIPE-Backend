using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Passwordless magic-link authentication endpoints.
///
/// Flow:
///   1. POST /request  → Generate token, send email (always 200, enumeration-safe).
///   2. User clicks link in email → browser opens the (tenant-scoped or platform) /magic-link page.
///   3. POST /verify   → Validate hash, atomically consume the single-use token, then either
///      - issue a session (same shape as password login),
///      - return <c>requiresWorkspaceSelection</c> + <c>availableWorkspaces</c> (token NOT yet consumed; call
///        /verify again with the chosen encrypted <c>tenantId</c>), or
///      - return <c>requires2FA</c> + <c>twoFactorPendingToken</c> (redeem via the 2FA verify endpoint, no password).
///
/// Rate limits:
///   Request: "password-reset" policy (5 / 15 min per IP) + per-account 60 s resend cooldown in the handler.
///   Verify:  "Login" policy (brute-force protection; tokens are 256-bit and expire in 10 min anyway).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/magic-link")]
[BelongsToModule("Auth")]
public sealed class MagicLinkController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of <see cref="MagicLinkController"/>.
    /// </summary>
    public MagicLinkController(ISender mediator) => _mediator = mediator;

    /// <summary>
    /// Request a magic-link sign-in email. Always returns 200 (enumeration-safe).
    /// </summary>
    [HttpPost("request")]
    [AllowAnonymous]
    [EnableRateLimiting("password-reset")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RequestMagicLink(
        [FromBody] MagicLinkRequestBody body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new RequestMagicLinkLoginCommand(body.Email, body.TenantId),
            ct
        );

        // Always 200 — never reveal whether the account exists
        return result.IsSuccess
            ? this.ToIdempotentOkResult(result, new { sent = true })
            : Ok(new { sent = true });
    }

    /// <summary>
    /// Verify a magic-link token and issue a session, a workspace picker or a 2FA challenge.
    /// </summary>
    [HttpPost("verify")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> VerifyMagicLink(
        [FromBody] MagicLinkVerifyBody body,
        CancellationToken ct
    )
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new VerifyMagicLinkLoginCommand(
                body.Token,
                body.TenantId,
                body.DeviceInfo,
                ip,
                body.StaySignedIn,
                body.IsPlatformAdmin
            ),
            ct
        );

        // Return the full auth response — CookieAuthMiddleware intercepts the body,
        // moves refreshToken into the httpOnly scr_refresh_token cookie, and strips it
        // (and staySignedIn) from the response body. Same pattern as AdminAuthController.Login.
        // Challenge / workspace-picker responses carry an empty refreshToken and pass through untouched,
        // including requires2FA + twoFactorPendingToken.
        return this.ToIdempotentOkResult(result);
    }
}
