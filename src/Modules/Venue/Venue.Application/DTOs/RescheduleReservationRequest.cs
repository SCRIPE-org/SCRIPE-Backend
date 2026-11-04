using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Represents the RescheduleReservationRequest type.
/// </summary>
public sealed record RescheduleReservationRequest(
    [Required] string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string? IdempotencyKey = null,
    string? PriceQuoteId = null);
