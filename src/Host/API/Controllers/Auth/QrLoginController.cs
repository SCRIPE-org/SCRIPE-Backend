using System.Globalization;
using API.Extensions;
using API.Middleware;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Security;
using Identity.Application.Commands.QrLogin;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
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
///      (or emitted via <c>X-Scripe-Relay-Refresh-Token</c> / <c>X-Scripe-Relay-Refresh-MaxAge</c> for verified S2S session relay)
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
    private readonly SessionRelayAuthenticator? _relayAuthenticator;
    private readonly IOptions<CookieAuthOptions>? _cookieAuthOptions;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="QrLoginController"/>.
    /// </summary>
    public QrLoginController(
        ISender mediator,
        IHostEnvironment env,
        IOptions<BrandingSettings>? brandingOptions = null,
        SessionRelayAuthenticator? relayAuthenticator = null,
        IOptions<CookieAuthOptions>? cookieAuthOptions = null,
        IOptions<CentralFederationOptions>? federationOptions = null
    )
    {
        _mediator = mediator;
        _env = env;
        _brandingOptions = brandingOptions;
        _relayAuthenticator = relayAuthenticator;
        _cookieAuthOptions = cookieAuthOptions;
        _federationOptions = federationOptions;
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
    /// Poll the current status of a QR login session. Supports authenticated custom-domain S2S
    /// session relay (<c>X-Scripe-Session-Relay-*</c>) before consuming approved single-use sessions.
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
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CheckStatus(string sessionId, CancellationToken ct)
    {
        var relayAuthenticated = false;
        if (HttpContext is not null && SessionRelayAuthenticator.HasAnyRelayHeader(Request))
        {
            var relayOutcome = await ValidateQrRelayRequestAsync(ct);
            if (!relayOutcome.IsAuthenticated)
            {
                return StatusCode(
                    relayOutcome.FailureStatusCode,
                    new
                    {
                        statusCode = relayOutcome.FailureStatusCode,
                        errorCode = relayOutcome.ErrorCode,
                        message = relayOutcome.ErrorMessage,
                    }
                );
            }

            relayAuthenticated = true;
        }

        var result = await _mediator.Send(new CheckQrSessionStatusCommand(sessionId), ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        // Tokens must never be cached by intermediaries/browsers.
        Response.Headers.CacheControl = "no-store";

        var status = result.Value;

        // Only the single winning poll carries a refresh token: emit S2S relay headers (with zero
        // Set-Cookie headers) when relay-authenticated, or move it into the httpOnly cookie for direct browser calls.
        if (!string.IsNullOrEmpty(status.RefreshToken))
        {
            var cookieMaxAge =
                (
                    _cookieAuthOptions
                    ?? HttpContext?.RequestServices?.GetService<IOptions<CookieAuthOptions>>()
                )
                    ?.Value
                    ?.CookieMaxAge
                ?? TimeSpan.FromDays(7);

            if (relayAuthenticated)
            {
                // QR approval is restricted to an authenticated user session.
                if (
                    status.Status != "approved"
                    || string.IsNullOrWhiteSpace(status.AccessToken)
                    || HttpContext!
                        .RequestServices.GetRequiredService<Identity.Application.Abstractions.IJwtService>()
                        .GetRelayResponsePrincipalType(status.AccessToken)
                        != AccountPrincipalTypes.User
                )
                    return StatusCode(
                        StatusCodes.Status502BadGateway,
                        new { errorCode = "INVALID_RELAY_PRINCIPAL" }
                    );
                Response.Headers[SessionRelayAuthenticator.ResponsePrincipalTypeHeader] =
                    AccountPrincipalTypes.User;
                var maxAgeSeconds = status.StaySignedIn
                    ? Math.Max(1L, (long)cookieMaxAge.TotalSeconds)
                    : 0L;
                Response.Headers[SessionRelayAuthenticator.ResponseRefreshTokenHeader] =
                    status.RefreshToken;
                Response.Headers[SessionRelayAuthenticator.ResponseRefreshMaxAgeHeader] =
                    maxAgeSeconds.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                var cookieName = _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
                AuthCookiePolicy.AppendRefreshTokenCookie(
                    Response,
                    HttpContext,
                    _env.IsDevelopment(),
                    cookieName,
                    status.RefreshToken,
                    status.StaySignedIn,
                    cookieMaxAge
                );

                var oidcCookieName =
                    _brandingOptions?.Value?.OidcSessionCookie ?? "scr.oidc.session";
                if (!string.IsNullOrWhiteSpace(oidcCookieName) && !Response.HasStarted)
                {
                    Response.Cookies.Delete(
                        oidcCookieName,
                        AuthCookiePolicy.CreateHttpOnlyCookieOptions(
                            HttpContext,
                            _env.IsDevelopment(),
                            path: "/",
                            preserveHttpsSecureInDev: true
                        )
                    );
                }

                Response.ClearSudoCookie(HttpContext);
            }
        }

        return Ok(status);
    }

    private async Task<SessionRelayValidationOutcome> ValidateQrRelayRequestAsync(
        CancellationToken ct
    )
    {
        var authenticator =
            _relayAuthenticator
            ?? HttpContext.RequestServices?.GetService<SessionRelayAuthenticator>();
        if (authenticator is null)
        {
            var fedOpts =
                _federationOptions
                ?? HttpContext.RequestServices?.GetService<IOptions<CentralFederationOptions>>();
            if (
                fedOpts is null
                || !fedOpts.Value.Enabled
                || !fedOpts.Value.EnableCustomDomainFirstPartySessionRelay
            )
            {
                return SessionRelayValidationOutcome.Fail(
                    StatusCodes.Status401Unauthorized,
                    "SESSION_RELAY_DISABLED",
                    "Session relay authentication is not enabled."
                );
            }

            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status503ServiceUnavailable,
                "SESSION_RELAY_UNAVAILABLE",
                "Session relay authenticator is not configured."
            );
        }

        return await authenticator.AuthenticateAsync(HttpContext, ct);
    }

    /// <summary>
    /// Approve a QR login session from an authenticated device. Marks it approved; the initiating device
    /// receives its own tokens on its next status poll (nothing is stored on the session).
    /// </summary>
    [HttpPost("approve")]
    [OperationalUserOnly]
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
    [OperationalUserOnly]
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
