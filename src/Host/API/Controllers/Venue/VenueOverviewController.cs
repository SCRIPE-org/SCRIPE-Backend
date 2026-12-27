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

/// <summary>
/// Authoritative aggregated Venue overview controller.
/// Provides sub-25ms unified operational status (KPIs, hourly loads, live upcoming bookings, and resource status)
/// to eliminate client-side N+1 query fanouts.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/venue-overview")]
[BelongsToModule("Venue")]
[API.Filters.Resource("venue-dashboard")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class VenueOverviewController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="VenueOverviewController"/>.</summary>
    public VenueOverviewController(ISender mediator) => _mediator = mediator;

    /// <summary>Gets the aggregated Venue overview dashboard snapshot for the requested facility and date.</summary>
    [HttpGet]
    [PermissionRequired("venue-dashboard.view")]
    [ProducesResponseType(typeof(VenueOverviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOverview(
        [FromQuery] string? facilityId,
        [FromQuery] string? date,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetVenueOverviewQuery(facilityId, date), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
