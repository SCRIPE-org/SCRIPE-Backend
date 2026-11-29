using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Unified SSO continuation/handoff redemption endpoint (<c>POST /api/v1/auth/sso/handoff</c>).
/// Redeems short-lived single-use <c>ExternalAuthHandoffTicket</c> handles issued by canonical
/// OIDC/SAML callbacks on <c>api.scripe.org</c> without exposing secrets in redirect URLs.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/sso")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]
public sealed class SsoHandoffController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="SsoHandoffController"/>.</summary>
    public SsoHandoffController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Atomically redeems a single-use <c>(code, state)</c> handoff ticket into session,
    /// workspace-selection, 2FA-continuation, or external-link completion payload.
    /// </summary>
    [HttpPost("handoff")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ExternalAuthHandoffResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RedeemHandoff(
        [FromBody] RedeemExternalAuthHandoffRequest request,
        CancellationToken ct
    )
    {
        var requestOrigin = Request.Headers.Origin.FirstOrDefault()?.Trim();
        var result = await _mediator.Send(
            new RedeemExternalAuthHandoffCommand(
                request.Code,
                request.State,
                requestOrigin,
                request.BrowserBindingNonce
            ),
            ct
        );

        return result.IsSuccess
            ? this.ToIdempotentOkResult(result, result.Value)
            : this.ErrorResult(result.Error);
    }
}
