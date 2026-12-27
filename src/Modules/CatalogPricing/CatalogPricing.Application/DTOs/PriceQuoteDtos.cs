using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Represents the CalculatePriceQuoteRequest type.
/// Supports both Venue rental quotes (with <see cref="SchedulableResourceId"/>) and generic
/// non-Venue Offering quotes (<see cref="SchedulableResourceId"/> = null).
/// </summary>
public sealed record CalculatePriceQuoteRequest(
    string OfferingId,
    string? SchedulableResourceId,
    string ContactId,
    int Quantity,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string CurrencyCode,
    DateTime ExpiresAtUtc,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
);

/// <summary>
/// Represents the PriceQuoteLineResponse type.
/// </summary>
public sealed record PriceQuoteLineResponse(
    string Description,
    PriceQuoteLineType LineType,
    decimal Amount,
    int SortOrder
);

/// <summary>
/// Represents the PriceQuoteTraceResponse type.
/// </summary>
public sealed record PriceQuoteTraceResponse(
    string Tier,
    bool Applied,
    string Reason,
    decimal? Amount
);

/// <summary>
/// Represents the PriceQuoteResponse type.
/// </summary>
public sealed record PriceQuoteResponse(
    string Id,
    string QuoteNumber,
    string OfferingId,
    string? SchedulableResourceId,
    string ContactId,
    int Quantity,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string CurrencyCode,
    decimal SubtotalAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal RoundingAdjustment,
    decimal GrandTotal,
    PriceQuoteStatus Status,
    DateTime ExpiresAtUtc,
    IReadOnlyList<PriceQuoteLineResponse> Lines,
    IReadOnlyList<PriceQuoteTraceResponse> Trace,
    bool WasIdempotentReplay,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
);

/// <summary>
/// Represents the OverridePriceQuoteRequest type.
/// </summary>
public sealed record OverridePriceQuoteRequest(decimal AdjustmentAmount, string Reason);

/// <summary>
/// Represents the PriceQuoteOverrideResponse type.
/// </summary>
public sealed record PriceQuoteOverrideResponse(
    string Id,
    string PriceQuoteId,
    decimal OriginalGrandTotal,
    decimal AdjustmentAmount,
    decimal OverriddenGrandTotal,
    string Reason,
    DateTime AppliedAtUtc,
    bool WasIdempotentReplay
);
