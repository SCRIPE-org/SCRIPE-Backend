using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Identity.Application.Queries.Public;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Public, unauthenticated aggregate platform statistics endpoint for the marketing site hero section.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/public")]
[BelongsToModule("Identity")]
[AllowAnonymous]
[EnableRateLimiting("per-user")]
public sealed class PublicPlatformStatsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="PublicPlatformStatsController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    public PublicPlatformStatsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets safe, non-sensitive aggregate platform counts for the public marketing hero.
    /// </summary>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Aggregate public platform statistics.</returns>
    [HttpGet("platform-stats")]
    [ProducesResponseType(typeof(PublicPlatformStatsResponse), StatusCodes.Status200OK)]
    [ResponseCache(Duration = 300)]
    public async Task<IActionResult> GetPlatformStats(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetPublicPlatformStatsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
