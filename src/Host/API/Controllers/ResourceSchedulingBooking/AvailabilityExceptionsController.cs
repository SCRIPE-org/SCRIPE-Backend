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
/// Availability exception endpoints. Creates a dated override (opening or closure) for a
/// schedulable resource — layer 2 of the Architecture Map §7 precedence chain.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("ResourceSchedulingBooking")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class AvailabilityExceptionsController : ControllerBase
{
    private readonly ISender _mediator;

    public AvailabilityExceptionsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Create a dated availability exception (opening or closure override) for a resource. An
    /// opening exception can never win over a hard safety closure (Blackout/MaintenanceBlock) —
    /// this endpoint never grants that privileged override.
    /// </summary>
    [HttpPost]
    [PermissionRequired("availability-exceptions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAvailabilityException(
          [FromBody] CreateAvailabilityExceptionRequest request,
          CancellationToken ct = default)
    {
        var command = new CreateAvailabilityExceptionCommand(
        request.ResourceId,
        request.TimeZoneId,
        request.StartLocal,
        request.EndLocal,
        request.Mode,
        request.Reason,
        request.Priority
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Created($"/api/v1/availability-exceptions/{result.Value}", new { id = result.Value });
    }
}
