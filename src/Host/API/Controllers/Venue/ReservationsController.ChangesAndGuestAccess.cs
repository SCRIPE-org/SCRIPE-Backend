using API.Extensions;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Mvc;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Queries;

namespace API.Controllers;

/// <summary>
/// Confirmed reservation change operations (T14 reschedule, T15 resource reassignment) and guest access management endpoints.
/// </summary>
public sealed partial class ReservationsController
{
    /// <summary>
    /// T14 — atomically move a Confirmed reservation to another interval on its current resource.
    /// </summary>
    [HttpPost("{id}/reschedule")]
    [PermissionRequired("reservations.reschedule")]
    [ProducesResponseType(typeof(ReservationLifecycleActionResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> RescheduleReservation(
        string id,
        [FromBody] RescheduleReservationRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new RescheduleReservationCommand(
                id,
                request.ResourceId,
                request.RequestedStartUtc,
                request.RequestedEndUtc,
                request.PriceQuoteId
            )
            {
                RowVersion = request.RowVersion,
            },
            ct
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// T15 — atomically move a Confirmed reservation to another resource at its current interval.
    /// </summary>
    [HttpPost("{id}/change-resource")]
    [PermissionRequired("reservations.change-resource")]
    [ProducesResponseType(typeof(ReservationLifecycleActionResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangeReservationResource(
        string id,
        [FromBody] ChangeReservationResourceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ChangeReservationResourceCommand(
                id,
                request.TargetResourceId,
                request.RequestedStartUtc,
                request.RequestedEndUtc,
                request.PriceQuoteId
            )
            {
                RowVersion = request.RowVersion,
            },
            ct
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>Generate or re-issue a secure guest link for this reservation.</summary>
    [HttpPost("{id}/guest-access")]
    [PermissionRequired("reservations.update")]
    [ProducesResponseType(typeof(GenerateGuestAccessResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GenerateGuestAccess(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GenerateGuestAccessCommand(id), ct);
        return this.ToIdempotentOkResult(result);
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
    public async Task<IActionResult> RevokeGuestAccess(
        string id,
        [FromQuery] string? reason = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RevokeGuestAccessCommand(id, reason), ct);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>Dispatch guest link via email communication channel to customer.</summary>
    [HttpPost("{id}/send-guest-link")]
    [PermissionRequired("reservations.update")]
    [ProducesResponseType(typeof(SendGuestLinkResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SendGuestLink(
        string id,
        [FromBody] SendGuestLinkRequest? request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new SendGuestLinkCommand(id, request?.RecipientEmail),
            ct
        );
        return this.ToIdempotentOkResult(result);
    }
}
