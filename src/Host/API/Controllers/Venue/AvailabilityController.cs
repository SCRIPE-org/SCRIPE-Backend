using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Venue.Application.DTOs;
using Venue.Application.Queries;

namespace API.Controllers;

/// <summary>Exposes live resource availability search over resolved calendar and block schedules.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/availability")]
[BelongsToModule("Venue")]
[API.Filters.Resource("availability-search")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AvailabilityController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="AvailabilityController"/>.</summary>
    public AvailabilityController(ISender mediator) => _mediator = mediator;

    /// <summary>Evaluates whether a schedulable resource can satisfy the requested local interval and quantity.</summary>
    [HttpGet("search")]
    [PermissionRequired("availability-search.view")]
    [ProducesResponseType(typeof(AvailabilitySearchResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromQuery] string resourceId,
        [FromQuery] string timeZoneId,
        [FromQuery] DateTime startLocal,
        [FromQuery] DateTime endLocal,
        [FromQuery] int quantity = 1,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new SearchAvailabilityQuery(resourceId, timeZoneId, startLocal, endLocal, quantity),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
