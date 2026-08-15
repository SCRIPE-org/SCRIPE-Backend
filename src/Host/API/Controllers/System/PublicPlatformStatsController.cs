using API.Extensions;
using Identity.Application.Queries.Public;
using Asp.Versioning;
using Core.Infrastructure.Architecture;

using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Public, unauthenticated platform stats for the marketing site's hero section.
///
/// DESIGN DECISION: intentionally minimal response surface — counts only, never
/// revenue/MRR or any per-tenant data. This endpoint is reachable by anyone on
/// the internet with no login, so nothing commercially sensitive belongs here.
///
/// Route prefix: /api/v1/public/... — same boundary convention as PublicStorefrontController.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/public")]
[BelongsToModule("Identity")]
[AllowAnonymous]
[EnableRateLimiting("per-user")]
public class PublicPlatformStatsController : ControllerBase
{
    private readonly ISender _mediator;

    public PublicPlatformStatsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get real, safe aggregate platform stats for the public marketing hero.</summary>
    [HttpGet("platform-stats")]
    [ProducesResponseType(typeof(PublicPlatformStatsResponse), StatusCodes.Status200OK)]
    [ResponseCache(Duration = 300)]
    public async Task<IActionResult> GetPlatformStats(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetPublicPlatformStatsQuery(), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }
}
