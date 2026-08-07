using API.Extensions;
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using ResourceSchedulingBooking.Application.Commands;
using ResourceSchedulingBooking.Application.DTOs;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Availability calendar endpoints. Defines a schedulable resource's base weekly availability —
/// layer 1 of the Architecture Map §7 precedence chain (base calendar → exception → blackout →
/// maintenance).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("ResourceSchedulingBooking")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class AvailabilityCalendarsController : ControllerBase
{
    private readonly ISender _mediator;

    public AvailabilityCalendarsController(ISender mediator)
    {
        _mediator = mediator;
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
          CancellationToken ct = default)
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

        return Created($"/api/v1/availability-calendars/{result.Value}", new { id = result.Value });
    }
}
