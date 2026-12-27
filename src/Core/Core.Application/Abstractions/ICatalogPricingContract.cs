using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal price quote validation result returned by CatalogPricing.
/// </summary>
public sealed record CatalogQuoteValidationDto(
    Guid QuoteId,
    Guid OfferingId,
    Guid ContactId,
    decimal GrandTotal,
    string CurrencyCode,
    DateTime ExpiresAtUtc,
    bool IsValid
);

/// <summary>
/// Cross-module contract for CatalogPricing commercial price authority.
/// Ensures commercial truth is established exclusively by CatalogPricing policies,
/// rejecting altered client prices, expired quotes, and unauthorized discounts.
/// </summary>
public interface ICatalogPricingContract
{
    /// <summary>
    /// Validates an existing quote or resolves an authoritative price quote for an offering and payer.
    /// Fails closed if the client attempted to alter the price, if the quote expired, or if currency mismatches.
    /// </summary>
    Task<Result<CatalogQuoteValidationDto>> ValidateOrResolveQuoteAsync(
        Guid tenantId,
        Guid? quoteId,
        Guid offeringId,
        Guid contactId,
        string requestedCurrency,
        decimal? clientPrice,
        CancellationToken ct = default
    );
}
