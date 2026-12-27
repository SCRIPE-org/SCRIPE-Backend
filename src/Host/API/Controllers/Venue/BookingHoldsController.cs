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
/// Booking hold endpoints. T03/T04 is the centerpiece booking command: atomically allocates
/// capacity and a quota slot for a booking and transitions the Reservation to Held. Idempotent on
/// <c>IdempotencyKey</c> (D-09) — a duplicate key returns the original result without
/// re-executing. The <c>/{id}</c> read, <c>/{id}/extend</c>, and <c>/{id}/release</c> routes have
/// no backing command yet and are not exposed.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("booking-holds")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class BookingHoldsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="BookingHoldsController"/> class.
    /// </summary>
    /// <param name="mediator">AstraFlow request sender used to dispatch booking hold queries and commands.</param>
    public BookingHoldsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of booking holds, optionally scoped to one reservation.
    /// </summary>
    [HttpGet]
    [PermissionRequired("booking-holds.view")]
    [ProducesResponseType(typeof(PagedResult<BookingHoldListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBookingHolds(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? reservationId = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetBookingHoldsQuery(page, pageSize, reservationId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get a booking hold by ID.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("booking-holds.view")]
    [ProducesResponseType(typeof(BookingHoldResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBookingHold(string id, CancellationToken ct = default)
    {
        var query = new GetBookingHoldByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// T03/T04 — create a hold: atomically allocate capacity and a quota slot for a booking
    /// request, transitioning the Reservation to Held. Valid from <c>Draft</c> (T04 walk-in fast
    /// path) or <c>Requested</c> (T03 normal path).
    /// </summary>
    [HttpPost]
    [PermissionRequired("booking-holds.create")]
    [ProducesResponseType(typeof(CreateHoldResult), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateHold(
        [FromBody] CreateHoldRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateHoldCommand(request.ReservationId);

        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentCreatedResult(
            result,
            result.IsSuccess ? $"/api/v1/booking-holds/{result.Value.BookingHoldId}" : string.Empty
        );
    }
}
