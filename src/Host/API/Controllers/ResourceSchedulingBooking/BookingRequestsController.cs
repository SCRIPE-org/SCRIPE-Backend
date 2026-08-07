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
/// Booking request endpoints. T02 formally submits a Draft reservation as a Requested booking,
/// writing the BookingRequest satellite row. The quote sub-route
/// (<c>/{id}/quote</c>) has no backing command yet and is not exposed.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("ResourceSchedulingBooking")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class BookingRequestsController : ControllerBase
{
    private readonly ISender _mediator;

    public BookingRequestsController(ISender mediator)
    {
        _mediator = mediator;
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
          CancellationToken ct = default)
    {
        var command = new RequestBookingCommand(request.ReservationId);

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Created($"/api/v1/booking-requests/{result.Value}", new { id = result.Value });
    }
}
