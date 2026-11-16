using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Queries.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Unified session-bound Sudo step-up verification endpoints.
/// Provides status inspection, non-downgrading factor verification (passkey, TOTP, password),
/// and explicit step-down locking.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/sudo")]
[BelongsToModule("Auth")]
[AdminOnly]
public sealed class SudoController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of <see cref="SudoController"/>.
    /// </summary>
    public SudoController(ISender mediator) => _mediator = mediator;

    /// <summary>
    /// Gets the caller's current session-bound Sudo elevation status, available factors, and mandatory policy.
    /// </summary>
    [HttpGet("status")]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(SudoStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetSudoStatusQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Begins an authenticated WebAuthn passkey challenge strictly bound to the current admin and
    /// dedicated <c>"sudo"</c> ceremony for Sudo step-up verification.
    /// </summary>
    [HttpPost("passkey/begin")]
    [EnableRateLimiting("passkey-auth")]
    [ProducesResponseType(typeof(PasskeyAuthenticationOptions), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> BeginPasskeyChallenge(CancellationToken ct)
    {
        var result = await _mediator.Send(new BeginSudoPasskeyCommand(), ct);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Verifies a step-up challenge factor and issues an HMAC-SHA256 session-bound X-Sudo-Token ticket.
    /// Rejects weaker fallback factors when policy mandates a stronger factor (403 Forbidden).
    /// </summary>
    [HttpPost("verify")]
    [EnableRateLimiting("passkey-auth")]
    [ProducesResponseType(typeof(SudoVerifyResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Verify([FromBody] VerifySudoRequest request, CancellationToken ct)
    {
        var result = await _mediator.Send(new VerifySudoCommand(request), ct);
        if (result.IsSuccess && HttpContext is not null)
        {
            Response.SetSudoCookie(
                HttpContext,
                result.Value.SudoToken,
                result.Value.ExpiresAtUtc
            );
        }

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Immediately revokes any active Sudo elevation ticket bound to the caller's current session.
    /// </summary>
    [HttpPost("lock")]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(SudoLockResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Lock(CancellationToken ct)
    {
        var result = await _mediator.Send(new LockSudoCommand(), ct);
        if (result.IsSuccess && HttpContext is not null)
        {
            Response.ClearSudoCookie(HttpContext);
        }

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
