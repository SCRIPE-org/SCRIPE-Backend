using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Application.DTOs;

public sealed record CalculatePriceQuoteRequest(
    string OfferingId,
    string SchedulableResourceId,
    string PartyId,
    int Quantity,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string CurrencyCode,
    DateTime ExpiresAtUtc,
    string IdempotencyKey);

public sealed record PriceQuoteLineResponse(
    string Description,
    PriceQuoteLineType LineType,
    decimal Amount,
    int SortOrder);

public sealed record PriceQuoteTraceResponse(
    string Tier,
    bool Applied,
    string Reason,
    decimal? Amount);

public sealed record PriceQuoteResponse(
    string Id,
    string QuoteNumber,
    string OfferingId,
    string? SchedulableResourceId,
    string PartyId,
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
    bool WasIdempotentReplay);

public sealed record OverridePriceQuoteRequest(
    decimal AdjustmentAmount,
    string Reason,
    string IdempotencyKey);

public sealed record PriceQuoteOverrideResponse(
    string Id,
    string PriceQuoteId,
    decimal OriginalGrandTotal,
    decimal AdjustmentAmount,
    decimal OverriddenGrandTotal,
    string Reason,
    DateTime AppliedAtUtc,
    bool WasIdempotentReplay);
