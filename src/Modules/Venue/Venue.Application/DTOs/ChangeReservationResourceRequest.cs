using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Request payload for T15: move a confirmed reservation to another resource while keeping its time interval.
/// </summary>
/// <param name="TargetResourceId">Encrypted identifier of the destination schedulable resource.</param>
/// <param name="RequestedStartUtc">Existing reservation start timestamp in UTC.</param>
/// <param name="RequestedEndUtc">Existing reservation end timestamp in UTC.</param>
/// <param name="PriceQuoteId">Optional encrypted replacement price quote identifier.</param>
/// <param name="RowVersion">Optional optimistic concurrency token for the reservation.</param>
public sealed record ChangeReservationResourceRequest(
    [Required] string TargetResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string? PriceQuoteId = null,
    byte[]? RowVersion = null
);
