using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

public sealed record RescheduleReservationRequest(
    [property: Required] string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    [property: Required] string IdempotencyKey,
    string? PriceQuoteId = null);
