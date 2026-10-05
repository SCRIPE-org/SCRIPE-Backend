using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

public sealed record ChangeReservationResourceRequest(
    [Required] string TargetResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    [Required] string IdempotencyKey,
    string? PriceQuoteId = null);
