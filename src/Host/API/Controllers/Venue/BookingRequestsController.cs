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
/// Booking request endpoints. T02 formally submits a Draft reservation as a Requested booking,
/// writing the BookingRequest satellite row. The quote sub-route
/// (<c>/{id}/quote</c>) has no backing command yet and is not exposed.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("booking-requests")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class BookingRequestsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="BookingRequestsController"/> class.
    /// </summary>
    /// <param name="mediator">AstraFlow request sender used to dispatch booking request queries and commands.</param>
    public BookingRequestsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of booking requests, optionally scoped to one reservation.
    /// </summary>
    [HttpGet]
    [PermissionRequired("booking-requests.view")]
    [ProducesResponseType(typeof(PagedResult<BookingRequestListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBookingRequests(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? reservationId = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetBookingRequestsQuery(page, pageSize, reservationId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get a booking request by ID.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("booking-requests.view")]
    [ProducesResponseType(typeof(BookingRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBookingRequest(string id, CancellationToken ct = default)
    {
        var query = new GetBookingRequestByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// T02 — transition a Reservation from Draft to Requested and write the BookingRequest
    /// satellite row marking the formal request.
    /// </summary>
    [HttpPost]
    [PermissionRequired("booking-requests.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RequestBooking(
        [FromBody] RequestBookingRequest request,
        CancellationToken ct = default
    )
    {
        var command = new RequestBookingCommand(request.ReservationId);

        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentCreatedResult(
            result,
            result.IsSuccess ? $"/api/v1/booking-requests/{result.Value}" : string.Empty,
            result.IsSuccess ? new { id = result.Value } : null
        );
    }
}
