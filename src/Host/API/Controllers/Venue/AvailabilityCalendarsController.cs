using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Queries;

namespace API.Controllers;

/// <summary>
/// Availability calendar endpoints. Defines a schedulable resource's base weekly availability —
/// layer 1 of the Architecture Map §7 precedence chain (base calendar → exception → blackout →
/// maintenance).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("availability-calendars")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AvailabilityCalendarsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="AvailabilityCalendarsController"/>.</summary>
    public AvailabilityCalendarsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of availability calendars, optionally scoped to one resource.
    /// </summary>
    [HttpGet]
    [PermissionRequired("availability-calendars.view")]
    [ProducesResponseType(
        typeof(PagedResult<AvailabilityCalendarListResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetAvailabilityCalendars(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? resourceId = null,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetAvailabilityCalendarsQuery(page, pageSize, resourceId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get an availability calendar by ID, including its weekly windows.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("availability-calendars.view")]
    [ProducesResponseType(typeof(AvailabilityCalendarResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAvailabilityCalendar(
        string id,
        CancellationToken ct = default
    )
    {
        var query = new GetAvailabilityCalendarByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Define a resource's base weekly availability: creates a new Active AvailabilityCalendar
    /// with its AvailabilityWindow children for an effective date range.
    /// </summary>
    [HttpPost]
    [PermissionRequired("availability-calendars.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DefineAvailability(
        [FromBody] DefineAvailabilityRequest request,
        CancellationToken ct = default
    )
    {
        var command = new DefineAvailabilityCommand(
            request.ResourceId,
            request.TimeZoneId,
            request.EffectiveFrom,
            request.EffectiveTo,
            request.Windows
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return this.ToIdempotentCreatedResult(
            result,
            $"/api/v1/availability-calendars/{result.Value}",
            new { id = result.Value }
        );
    }

    /// <summary>Replace an availability calendar's complete recurring pattern.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("availability-calendars.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ReplaceAvailability(
        string id,
        [FromBody] ReplaceAvailabilityCalendarRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ReplaceAvailabilityCalendarCommand(
            id,
            request.TimeZoneId,
            request.EffectiveFrom,
            request.EffectiveTo,
            request.Windows,
            request.ExpectedVersion,
            request.RowVersion
        );
        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result);
    }
}
