using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request DTO for confirming a held reservation (T06) — converts the hold and consumes the quota slot.</summary>
public sealed record ConfirmReservationRequest(
    [Required] string IdempotencyKey,
    /// <summary>Optional encrypted CatalogPricing quote id. When supplied, confirmation captures
    /// and binds an immutable commercial snapshot.</summary>
    string? PriceQuoteId = null
);
