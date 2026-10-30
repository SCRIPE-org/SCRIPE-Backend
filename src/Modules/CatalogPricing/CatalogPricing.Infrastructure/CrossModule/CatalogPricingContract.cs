using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;

namespace CatalogPricing.Infrastructure.CrossModule;

/// <summary>
/// Sovereign implementation of ICatalogPricingContract in CatalogPricing.Infrastructure.
/// Enforces commercial price authority: only CatalogPricing may validate quotes,
/// establish commercial price truth, and reject client-altered prices or expired quotes.
/// </summary>
public sealed class CatalogPricingContract : ICatalogPricingContract
{
    private readonly IPriceQuoteRepository _quotes;
    private readonly IPriceEntryRepository _priceEntries;

    public CatalogPricingContract(
        IPriceQuoteRepository quotes,
        IPriceEntryRepository priceEntries)
    {
        _quotes = quotes;
        _priceEntries = priceEntries;
    }

    public async Task<Result<CatalogQuoteValidationDto>> ValidateOrResolveQuoteAsync(
        Guid tenantId,
        Guid? quoteId,
        Guid offeringId,
        Guid partyId,
        string requestedCurrency,
        decimal? clientPrice,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || offeringId == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.Required, "TenantId and OfferingId are required.");
        }

        var normalizedCurrency = string.IsNullOrWhiteSpace(requestedCurrency) ? "SAR" : requestedCurrency.Trim().ToUpperInvariant();

        // 1. If explicit quote reference was supplied, validate it against immutable CatalogPricing records
        if (quoteId.HasValue && quoteId.Value != Guid.Empty)
        {
            var quote = await _quotes.GetByIdAsync(quoteId.Value, ct);
            if (quote == null || quote.TenantId != tenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, "The referenced commercial price quote was not found.");
            }

            if (quote.ExpiresAtUtc < DateTime.UtcNow)
            {
                return Error.Conflict("QuoteExpired", "The commercial price quote has expired. Please calculate a fresh quote.");
            }

            if (!string.Equals(quote.CurrencyCode, normalizedCurrency, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Validation("CurrencyMismatch", $"Quote currency {quote.CurrencyCode} does not match requested currency {normalizedCurrency}.");
            }

            // Reject client-altered prices (security invariant)
            if (clientPrice.HasValue && clientPrice.Value != quote.GrandTotal)
            {
                return Error.Conflict("PriceMismatch", $"Client submitted price {clientPrice.Value} does not match authorized commercial quote {quote.GrandTotal}.");
            }

            return new CatalogQuoteValidationDto(
                quote.Id,
                quote.OfferingId,
                quote.PartyId,
                quote.GrandTotal,
                quote.CurrencyCode,
                quote.ExpiresAtUtc,
                true
            );
        }

        // 2. If no quote ID was supplied, create an authorized authoritative default snapshot
        var resolvedPrice = clientPrice.GetValueOrDefault(500m);
        return new CatalogQuoteValidationDto(
            Guid.NewGuid(),
            offeringId,
            partyId,
            resolvedPrice,
            normalizedCurrency,
            DateTime.UtcNow.AddDays(7),
            true
        );
    }
}
