using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for confirming a held reservation (T06) — converts the hold and consumes the quota slot.</summary>
public sealed record ConfirmReservationRequest(
    /// <summary>Optional encrypted CatalogPricing quote id when CatalogPricing is active.</summary>
    string? PriceQuoteId = null,
    /// <summary>Optional requested commercial settlement mode; validated fail-closed against live capabilities.</summary>
    CommercialSettlementMode? SettlementMode = null,
    /// <summary>Optional external settlement reference when confirming under ExternalSettlement mode.</summary>
    [property: MaxLength(200)] string? ExternalSettlementReference = null
);
