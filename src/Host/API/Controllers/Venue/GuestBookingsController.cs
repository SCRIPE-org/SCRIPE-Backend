using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Application.Services;

namespace API.Controllers.Venue;

/// <summary>
/// Public guest endpoints for SCRIPE Venue No-App Guest Experience (Layer 1).
/// Designed strictly to prevent raw bearer credentials in URLs:
/// Clients receive /bookings/guest#token via email/SMS, extract the fragment in-browser,
/// and exchange it via POST /api/v1/venue/guest/session body for a short-lived guest session.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/venue/guest")]
[BelongsToModule("Venue")]
[AllowAnonymous]
public sealed class GuestBookingsController : ControllerBase
{
    private const string SessionCookieName = "scr_guest_session";
    private readonly ISender _mediator;
    private readonly IWebHostEnvironment _env;
    private readonly GuestSessionTokenService _sessionService;

    /// <summary>
    /// Initializes a new instance of the <see cref="GuestBookingsController"/> class.
    /// </summary>
    /// <param name="mediator">AstraFlow request sender used to dispatch guest queries and commands.</param>
    /// <param name="env">Host environment used to determine secure cookie flags.</param>
    /// <param name="sessionService">Signed guest session token validation service.</param>
    public GuestBookingsController(
        ISender mediator,
        IWebHostEnvironment env,
        GuestSessionTokenService sessionService
    )
    {
        _mediator = mediator;
        _env = env;
        _sessionService = sessionService;
    }

    /// <summary>
    /// Exchanges an unauthenticated bearer token (from URL fragment) for a scoped, short-lived session.
    /// Sets an HttpOnly, Secure, SameSite cookie and returns session token and reservation preview.
    /// </summary>
    [HttpPost("session")]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(ExchangeGuestSessionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExchangeSession(
        [FromBody] ExchangeGuestSessionApiRequest request,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(request?.Token))
        {
            return this.ErrorResult(
                Error.Validation("GuestToken.Required", "Guest access token is required.")
            );
        }

        var command = new ExchangeGuestSessionCommand(request.Token.Trim());
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ToIdempotentOkResult(result);
        }

        var expiresAtUtc = new DateTimeOffset(
            DateTime.SpecifyKind(result.Value.ExpiresAtUtc, DateTimeKind.Utc)
        );
        Response.Cookies.Append(
            SessionCookieName,
            result.Value.GuestSessionToken,
            BuildGuestSessionCookieOptions(expiresAtUtc)
        );

        // Web session secrecy: credential is held exclusively in HttpOnly cookie, never in browser JS
        var safeResponse = result.Value with
        {
            GuestSessionToken = string.Empty,
        };
        return this.ToIdempotentOkResult(result, safeResponse);
    }

    /// <summary>
    /// Reads authoritative booking view for the authenticated guest session.
    /// </summary>
    [HttpGet("booking")]
    [EnableRateLimiting("PerIp")]
    [ProducesResponseType(typeof(GuestReservationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetBooking(CancellationToken ct = default)
    {
        var session = ResolveSession();
        if (session is null)
        {
            return this.UnauthorizedError("A valid guest session is required.");
        }

        var query = new GetGuestReservationViewQuery(session);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Self-service cancellation by guest according to venue channel policy and authoritative booking policy.
    /// </summary>
    [HttpPost("booking/cancel")]
    [EnableRateLimiting("PerIp")]
    [ProducesResponseType(typeof(CancelGuestReservationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelBooking(
        [FromBody] GuestCancelBookingApiRequest request,
        CancellationToken ct = default
    )
    {
        var session = ResolveSession();
        if (session is null)
        {
            return this.UnauthorizedError("A valid guest session is required.");
        }

        var idempotencyKey = this.GetIdempotencyKey();

        var command = new CancelGuestReservationCommand(
            session,
            request?.Reason ?? "Cancelled by guest via guest portal",
            idempotencyKey
        );

        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }

    private GuestSessionData? ResolveSession()
    {
        var token = ResolveSessionToken();
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var session = _sessionService.TryValidateSessionToken(token, DateTime.UtcNow);
        if (session is not null)
        {
            HttpContext.Items["GuestTenantId"] = session.TenantId;
        }

        return session;
    }

    /// <summary>
    /// Terminates the guest session and clears the cookie.
    /// </summary>
    [HttpPost("logout")]
    [EnableRateLimiting("PerIp")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(SessionCookieName, BuildGuestSessionCookieOptions());

        return Ok(new { success = true });
    }

    private CookieOptions BuildGuestSessionCookieOptions(DateTimeOffset? expires = null)
    {
        var options = AuthCookiePolicy.CreateHttpOnlyCookieOptions(
            HttpContext,
            _env.IsDevelopment(),
            path: "/",
            preserveHttpsSecureInDev: true
        );
        options.Expires = expires;
        return options;
    }

    private string? ResolveSessionToken()
    {
        if (
            Request.Cookies.TryGetValue(SessionCookieName, out var cookieToken)
            && !string.IsNullOrWhiteSpace(cookieToken)
        )
        {
            return cookieToken;
        }

        if (
            Request.Headers.TryGetValue("X-Guest-Session", out var headerToken)
            && !string.IsNullOrWhiteSpace(headerToken)
        )
        {
            return headerToken.ToString();
        }

        var authHeader = Request.Headers.Authorization.ToString();
        if (
            !string.IsNullOrWhiteSpace(authHeader)
            && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        )
        {
            return authHeader["Bearer ".Length..].Trim();
        }

        return null;
    }
}
