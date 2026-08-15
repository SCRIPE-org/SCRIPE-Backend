using API.Extensions;
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using ResourceSchedulingBooking.Application.Commands;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Application.Queries;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Reservation lifecycle entry point. T01 creates the single Reservation row — in Draft status —
/// that carries a booking through its entire lifecycle (Decision Register D-01). Query/read
/// endpoints and the state-transition action routes (confirm, reschedule, cancel, check-in,
/// complete, no-show) are later work packages; no backing command exists for them yet.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("ResourceSchedulingBooking")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class ReservationsController : ControllerBase
{
    private readonly ISender _mediator;

    public ReservationsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of reservations, optionally scoped to one resource.
    /// </summary>
    [HttpGet]
    [PermissionRequired("reservations.view")]
    [ProducesResponseType(typeof(PagedResult<ReservationListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReservations(
                [FromQuery] int page = 1,
                [FromQuery] int pageSize = 20,
                [FromQuery] string? resourceId = null,
                CancellationToken ct = default)
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetReservationsQuery(page, pageSize, resourceId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
        ? Ok(result.Value)
        : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get a reservation by ID.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("reservations.view")]
    [ProducesResponseType(typeof(ReservationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetReservation(string id, CancellationToken ct = default)
    {
        var query = new GetReservationByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
        ? Ok(result.Value)
        : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// T01 — create a booking draft (Reservation in Draft status) for a schedulable resource.
    /// </summary>
    [HttpPost]
    [PermissionRequired("reservations.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateBookingDraft(
          [FromBody] CreateBookingDraftRequest request,
          CancellationToken ct = default)
    {
        var command = new CreateBookingDraftCommand(
        request.ResourceId,
        request.CustomerPartyId,
        request.BookerPartyId,
        request.PayerPartyId,
        request.RequestedStartUtc,
        request.RequestedEndUtc,
        request.Quantity
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Created($"/api/v1/reservations/{result.Value}", new { id = result.Value });
    }
}
