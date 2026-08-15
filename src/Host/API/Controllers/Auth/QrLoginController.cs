
using API.Extensions;
using Asp.Versioning;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.QrLogin;
using Identity.Application.DTOs.Auth;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// QR code cross-device sign-in endpoints.
///
/// Flow:
///   1. POST /session      → Create QR session (desktop, no auth)
///   2. GET  /session/{id} → Poll session status (desktop, no auth)
///   3. POST /approve      → Approve session from authenticated device (mobile)
///   4. POST /reject       → Reject session from authenticated device (mobile)
///
/// Sessions expire after 5 minutes. Cleaned up by QrSessionCleanupJob.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/qr-login")]
[BelongsToModule("Auth")]
public class QrLoginController : ControllerBase
{
    private readonly ISender _mediator;

    public QrLoginController(ISender mediator) => _mediator = mediator;

    /// <summary>
    /// Create a new QR login session. Returns session token for QR code generation.
    /// </summary>
    [HttpPost("session")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(QrSessionCreatedResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateSession(
        [FromBody] CreateQrSessionRequest body,
        CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = Request.Headers.UserAgent.ToString();

        var result = await _mediator.Send(
            new CreateQrSessionCommand(body.TenantId, ip, userAgent),
            ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    [HttpGet("session/{sessionId}/status")]
    [AllowAnonymous]
    [EnableRateLimiting("qr-poll")]
    [ProducesResponseType(typeof(QrSessionStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CheckStatus(
        string sessionId,
        CancellationToken ct)
    {
        var result = await _mediator.Send(
            new CheckQrSessionStatusQuery(sessionId),
            ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Approve a QR login session from an authenticated device.
    /// Issues tokens for the initiating device and stores them on the session.
    /// </summary>
    [HttpPost("approve")]
    [Authorize]
    [EnableRateLimiting("per-user")]
    [ProducesResponseType(typeof(QrApprovalConfirmation), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ApproveSession(
        [FromBody] ApproveQrSessionRequest body,
        CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var result = await _mediator.Send(
            new ApproveQrSessionCommand(body.SessionToken, body.DeviceInfo, ip),
            ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Reject a QR login session.
    /// </summary>
    [HttpPost("reject")]
    [Authorize]
    [EnableRateLimiting("per-user")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RejectSession(
        [FromBody] RejectQrSessionRequest body,
        CancellationToken ct)
    {
        var result = await _mediator.Send(
            new RejectQrSessionCommand(body.SessionToken),
            ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok();
    }
}
