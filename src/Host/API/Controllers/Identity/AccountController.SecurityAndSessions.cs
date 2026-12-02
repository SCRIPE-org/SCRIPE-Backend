using API.Extensions;
using Core.Infrastructure.Security;
using global::Identity.Application.Commands.Account;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.Queries.Account;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Security posture, active sessions, and audit activity endpoints for <see cref="AccountController"/>.
/// </summary>
public sealed partial class AccountController
{
    /// <summary>
    /// Retrieves security posture, 2FA/passkey status, Sudo state, and CIDR allowlist settings.
    /// </summary>
    [HttpGet("security")]
    [ProducesResponseType(typeof(AccountSecurityDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetSecurity(CancellationToken ct) =>
        SendResult(new GetAccountSecurityQuery(), ct);

    /// <summary>
    /// Updates CIDR allowlists, requests Sudo elevation, or executes emergency account lockdown.
    /// </summary>
    [HttpPut("security")]
    [ProducesResponseType(typeof(AccountSecurityDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSecurity(
        [FromBody] UpdateAccountSecurityRequest request,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(
            new UpdateAccountSecurityCommand(request) { RowVersion = request.RowVersion },
            ct
        );

        if (result.IsSuccess && request.TriggerEmergencyLockdown)
        {
            ClearLockdownSessionCookies();
        }

        return this.ToIdempotentOkResult(result);
    }

    private void ClearLockdownSessionCookies()
    {
        var isDevelopment = _hostEnvironment?.IsDevelopment() ?? false;
        var refreshCookieName = _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
        var oidcCookieName = _brandingOptions?.Value?.OidcSessionCookie ?? "scr.oidc.session";

        AuthCookiePolicy.ClearSessionCookies(
            Response,
            HttpContext,
            isDevelopment,
            refreshCookieName,
            oidcCookieName
        );
    }

    /// <summary>
    /// Lists active sessions and connected workstation nodes for the current administrator.
    /// </summary>
    [HttpGet("sessions")]
    [ProducesResponseType(typeof(AccountSessionsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetSessions(CancellationToken ct) =>
        SendResult(new GetAccountSessionsQuery(), ct);

    /// <summary>
    /// Revokes a specific active administrator session by encrypted identifier.
    /// </summary>
    [HttpDelete("sessions/{sessionId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeSession(string sessionId, CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();

        var result = await _sender.Send(new RevokeSessionCommand(userId, sessionId), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Revokes all active sessions for the current administrator and evicts browser session cookies.
    /// </summary>
    [HttpPost("sessions/revoke-all")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeAllSessions(CancellationToken ct)
    {
        if (!TryGetAdminId(out var userId))
            return Unauthorized();

        var result = await _sender.Send(new RevokeAllSessionsCommand(userId, null), ct);
        if (result.IsSuccess)
        {
            ClearLockdownSessionCookies();
        }

        return this.ToIdempotentOkResult(
            result,
            responseBody: new { message = "All sessions revoked." }
        );
    }

    /// <summary>
    /// Retrieves personal security and audit activity with a bounded page size of 1–100 entries.
    /// </summary>
    [HttpGet("activity")]
    [ProducesResponseType(typeof(AccountActivityDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetActivity(
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] int pageSize = 50,
        [FromQuery] int page = 1,
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        [FromQuery] string? outcome = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Max(page, 1);
        return SendResult(
            new GetAccountActivityQuery(search, category, pageSize, page, fromUtc, toUtc, outcome),
            ct
        );
    }
}
