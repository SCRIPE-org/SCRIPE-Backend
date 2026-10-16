using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Represents the RescheduleReservationRequest type.
/// </summary>
public sealed record RescheduleReservationRequest(
    [Required] string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    [Required] string IdempotencyKey,
    string? PriceQuoteId = null);
