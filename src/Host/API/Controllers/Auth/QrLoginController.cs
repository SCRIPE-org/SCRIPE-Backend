using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.QrLogin;
using Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace API.Controllers;

/// <summary>
/// QR code cross-device sign-in endpoints.
///
/// Flow:
///   1. POST /session              → Create QR session (desktop, no auth; optional ENCRYPTED tenantId, empty = platform)
///   2. GET  /session/{id}/status  → Poll session status (desktop, no auth); on the single poll that collects an
///      approved session the access token is in the body and the refresh token is set as the httpOnly cookie
///   3. POST /approve              → Approve session from authenticated device (mobile; same tenant as the session)
///   4. POST /reject               → Reject session from authenticated device (mobile; same tenant as the session)
///
/// Sessions expire after 5 minutes (QrSessionCleanupJob deletes them) and can be collected exactly once.
/// No token is stored on a session: tokens are minted at collection time.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/qr-login")]
[BelongsToModule("Auth")]
public sealed class QrLoginController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IHostEnvironment _env;
    private readonly IOptions<BrandingSettings>? _brandingOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="QrLoginController"/>.
    /// </summary>
    public QrLoginController(
        ISender mediator,
        IHostEnvironment env,
        IOptions<BrandingSettings>? brandingOptions = null
    )
    {
        _mediator = mediator;
        _env = env;
        _brandingOptions = brandingOptions;
    }

    /// <summary>
    /// Create a new QR login session. Returns session token for QR code generation.
    /// </summary>
    [HttpPost("session")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(QrSessionCreatedResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> CreateSession(
        [FromBody] CreateQrSessionRequest body,
        CancellationToken ct
    )
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = Request.Headers.UserAgent.ToString();

        var result = await _mediator.Send(
            new CreateQrSessionCommand(body.TenantId, ip, userAgent),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Poll the current status of a QR login session.
    /// </summary>
    [HttpGet("session/{sessionId}/status")]
    [AllowAnonymous]
    [EnableRateLimiting("qr-poll")]
    [ProducesResponseType(typeof(QrSessionStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> CheckStatus(string sessionId, CancellationToken ct)
    {
        var result = await _mediator.Send(new CheckQrSessionStatusCommand(sessionId), ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        // Tokens must never be cached by intermediaries/browsers.
        Response.Headers.CacheControl = "no-store";

        var status = result.Value;

        // Only the single winning poll carries a refresh token: move it into the httpOnly cookie
        // (same cookie contract as CookieAuthMiddleware, which only intercepts POST endpoints).
        // The refresh token is [JsonIgnore]d and therefore never appears in the body.
        if (!string.IsNullOrEmpty(status.RefreshToken))
        {
            var cookieName = _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
            Response.Cookies.Append(
                cookieName,
                status.RefreshToken,
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = !_env.IsDevelopment(),
                    SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.None,
                    Path = "/",
                    MaxAge = status.StaySignedIn ? TimeSpan.FromDays(7) : null,
                }
            );
        }

        return Ok(status);
    }

    /// <summary>
    /// Approve a QR login session from an authenticated device. Marks it approved; the initiating device
    /// receives its own tokens on its next status poll (nothing is stored on the session).
    /// </summary>
    [HttpPost("approve")]
    [Authorize]
    [EnableRateLimiting("per-user")]
    [ProducesResponseType(typeof(QrApprovalConfirmation), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ApproveSession(
        [FromBody] ApproveQrSessionRequest body,
        CancellationToken ct
    )
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var result = await _mediator.Send(
            new ApproveQrSessionCommand(body.SessionToken, body.DeviceInfo, ip),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Reject a QR login session.
    /// </summary>
    [HttpPost("reject")]
    [Authorize]
    [EnableRateLimiting("per-user")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RejectSession(
        [FromBody] RejectQrSessionRequest body,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new RejectQrSessionCommand(body.SessionToken), ct);

        return this.ToIdempotentOkResult(result);
    }
}
