using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

public sealed record ChangeReservationResourceRequest(
    [property: Required] string TargetResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    [property: Required] string IdempotencyKey,
    string? PriceQuoteId = null);
