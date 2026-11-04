using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Represents the ChangeReservationResourceRequest type.
/// </summary>
public sealed record ChangeReservationResourceRequest(
    [Required] string TargetResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string? IdempotencyKey = null,
    string? PriceQuoteId = null);
