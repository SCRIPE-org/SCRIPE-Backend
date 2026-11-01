using API.Extensions;
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Reservation lifecycle entry point. T01 creates the single Reservation row � in Draft status �
/// that carries a booking through its entire lifecycle (Decision Register D-01). Query/read
/// endpoints and explicit state-transition action routes keep each critical operation independently
/// authorized and idempotent; arbitrary status PATCH is intentionally not exposed.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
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
                [FromQuery] string? customerPartyId = null,
                CancellationToken ct = default)
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetReservationsQuery(page, pageSize, resourceId, customerPartyId);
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
    /// Canonical RSB-owned operational detail for one reservation. Party and Facility enrichment
    /// remain outside RSB and are represented here only by encrypted stable identifiers.
    /// </summary>
    [HttpGet("{id}/operational-detail")]
    [PermissionRequired("reservations.view")]
    [ProducesResponseType(typeof(ReservationOperationalDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOperationalDetail(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetReservationOperationalDetailQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// T01 � create a booking draft (Reservation in Draft status) for a schedulable resource.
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
        request.Quantity,
        request.IdempotencyKey
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Created($"/api/v1/reservations/{result.Value}", new { id = result.Value });
    }

    /// <summary>
    /// T06 � confirm a held reservation. Converts the owning BookingHold (Active ? Converted) and
    /// transitions the Reservation (Held ? Confirmed) in one transaction, then moves the tenant's
    /// quota slot from reserved to used. Idempotent on <c>IdempotencyKey</c>: replaying a key returns
    /// the original result without reconfirming.
    /// </summary>
    [HttpPost("{id}/confirm")]
    [PermissionRequired("reservations.confirm")]
    [ProducesResponseType(typeof(ConfirmReservationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ConfirmReservation(
          string id,
          [FromBody] ConfirmReservationRequest request,
          CancellationToken ct = default)
    {
        var command = new ConfirmReservationCommand(id, request.IdempotencyKey, request.PriceQuoteId);

        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>T09 � mark a Confirmed reservation as CheckedIn.</summary>
    [HttpPost("{id}/check-in")]
    [PermissionRequired("reservations.check-in")]
    [ProducesResponseType(typeof(ReservationLifecycleActionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CheckInReservation(
        string id,
        [FromBody] ReservationLifecycleActionRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new CheckInReservationCommand(id, request.IdempotencyKey), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>T10 � complete a CheckedIn reservation and release its capacity.</summary>
    [HttpPost("{id}/complete")]
    [PermissionRequired("reservations.complete")]
    [ProducesResponseType(typeof(ReservationLifecycleActionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CompleteReservation(
        string id,
        [FromBody] ReservationLifecycleActionRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new CompleteReservationCommand(id, request.IdempotencyKey), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// T12 � mark a Confirmed reservation as NoShow, preserving the operator's mandatory reason and
    /// releasing capacity in the same RSB transaction.
    /// </summary>
    [HttpPost("{id}/no-show")]
    [PermissionRequired("reservations.no-show")]
    [ProducesResponseType(typeof(ReservationLifecycleActionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> MarkReservationNoShow(
        string id,
        [FromBody] MarkReservationNoShowRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new MarkReservationNoShowCommand(id, request.IdempotencyKey, request.Reason), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>T13 � cancel an eligible pre-arrival reservation, release current capacity, and
    /// preserve the required operational reason. CheckedIn cancellation is the separate T17 flow.</summary>
    [HttpPost("{id}/cancel")]
    [PermissionRequired("reservations.cancel")]
    [ProducesResponseType(typeof(ReservationLifecycleActionResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelReservation(string id, [FromBody] CancelReservationRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new CancelReservationCommand(id, request.IdempotencyKey, request.Reason), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>T14 � atomically move a Confirmed reservation to another interval on its current resource.</summary>
    [HttpPost("{id}/reschedule")]
    [PermissionRequired("reservations.reschedule")]
    [ProducesResponseType(typeof(ReservationLifecycleActionResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> RescheduleReservation(string id, [FromBody] RescheduleReservationRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new RescheduleReservationCommand(
            id, request.ResourceId, request.RequestedStartUtc, request.RequestedEndUtc, request.IdempotencyKey, request.PriceQuoteId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>T15 � atomically move a Confirmed reservation to another resource at its current interval.</summary>
    [HttpPost("{id}/change-resource")]
    [PermissionRequired("reservations.change-resource")]
    [ProducesResponseType(typeof(ReservationLifecycleActionResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangeReservationResource(string id, [FromBody] ChangeReservationResourceRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new ChangeReservationResourceCommand(
            id, request.TargetResourceId, request.RequestedStartUtc, request.RequestedEndUtc, request.IdempotencyKey, request.PriceQuoteId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Generate or re-issue a secure guest link for this reservation.</summary>
    [HttpPost("{id}/guest-access")]
    [PermissionRequired("reservations.view")]
    [ProducesResponseType(typeof(GenerateGuestAccessResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GenerateGuestAccess(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GenerateGuestAccessCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Inspect current guest access metadata for this reservation.</summary>
    [HttpGet("{id}/guest-access")]
    [PermissionRequired("reservations.view")]
    [ProducesResponseType(typeof(GuestAccessStatusResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGuestAccessStatus(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetGuestAccessStatusQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Revoke active guest link for this reservation.</summary>
    [HttpDelete("{id}/guest-access")]
    [PermissionRequired("reservations.cancel")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeGuestAccess(string id, [FromQuery] string? reason = null, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new RevokeGuestAccessCommand(id, reason), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Dispatch guest link via email communication channel to customer.</summary>
    [HttpPost("{id}/send-guest-link")]
    [PermissionRequired("reservations.view")]
    [ProducesResponseType(typeof(SendGuestLinkResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendGuestLink(string id, [FromBody] SendGuestLinkRequest? request, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new SendGuestLinkCommand(id, request?.RecipientEmail), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
