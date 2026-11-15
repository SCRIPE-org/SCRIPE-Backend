using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Request payload to reschedule a reservation to a new resource or time window.
/// </summary>
/// <param name="ResourceId">Encrypted identifier of the schedulable resource.</param>
/// <param name="RequestedStartUtc">Requested start timestamp in UTC.</param>
/// <param name="RequestedEndUtc">Requested end timestamp in UTC.</param>
/// <param name="PriceQuoteId">Optional encrypted replacement price quote identifier.</param>
/// <param name="RowVersion">Optional optimistic concurrency token for the reservation.</param>
public sealed record RescheduleReservationRequest(
    [Required] string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string? PriceQuoteId = null,
    byte[]? RowVersion = null
);
