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

/// <summary>Bounded operator day-calendar read over RSB-owned allocation truth.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("reservations")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class OperationsCalendarController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="OperationsCalendarController"/>.</summary>
    public OperationsCalendarController(ISender mediator) => _mediator = mediator;

    /// <summary>Gets the bounded operator day calendar for the requested local date, time zone, and optional resource filter.</summary>
    [HttpGet]
    [PermissionRequired("reservations.view")]
    [ProducesResponseType(typeof(OperationsCalendarResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDay(
        [FromQuery] DateOnly? dateLocal,
        [FromQuery] string? timeZoneId,
        [FromQuery] string? resourceIds,
        CancellationToken ct = default
    )
    {
        var boundedResources = (resourceIds ?? string.Empty).Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        var result = await _mediator.Send(
            new GetOperationsCalendarQuery(dateLocal, timeZoneId ?? string.Empty, boundedResources),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
