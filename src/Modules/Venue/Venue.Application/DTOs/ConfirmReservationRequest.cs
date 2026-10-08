using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for confirming a held reservation (T06) — converts the hold and consumes the quota slot.</summary>
/// <summary>
/// Represents the ConfirmReservationRequest type.
/// </summary>
public sealed record ConfirmReservationRequest(
    [Required] string IdempotencyKey,
    /// <summary>Encrypted CatalogPricing quote id. Confirmation always captures and binds an
    /// immutable commercial snapshot; payment is not a confirmation prerequisite.</summary>
    [Required] string PriceQuoteId
);
