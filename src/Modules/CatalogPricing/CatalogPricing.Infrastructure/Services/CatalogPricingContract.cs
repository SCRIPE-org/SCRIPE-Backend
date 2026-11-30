using CatalogPricing.Application.Abstractions;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace CatalogPricing.Infrastructure.Services;

/// <summary>
/// Sovereign implementation of ICatalogPricingContract in CatalogPricing.Infrastructure.
/// Enforces commercial price authority: only CatalogPricing may validate quotes,
/// establish commercial price truth, and reject client-altered prices or expired quotes.
/// </summary>
public sealed class CatalogPricingContract : ICatalogPricingContract
{
    private readonly IPriceQuoteRepository _quotes;
    private readonly IPriceEntryRepository _priceEntries;
    private readonly ICustomerAgreementRateRepository _agreements;
    private readonly ICatalogPricingUnitOfWork _unitOfWork;

    public CatalogPricingContract(
        IPriceQuoteRepository quotes,
        IPriceEntryRepository priceEntries,
        ICustomerAgreementRateRepository agreements,
        ICatalogPricingUnitOfWork unitOfWork
    )
    {
        _quotes = quotes;
        _priceEntries = priceEntries;
        _agreements = agreements;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CatalogQuoteValidationDto>> ValidateOrResolveQuoteAsync(
        Guid tenantId,
        Guid? quoteId,
        Guid offeringId,
        Guid partyId,
        string requestedCurrency,
        decimal? clientPrice,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || offeringId == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.Required, "TenantId and OfferingId are required.");
        }

        var normalizedCurrency = string.IsNullOrWhiteSpace(requestedCurrency)
            ? "SAR"
            : requestedCurrency.Trim().ToUpperInvariant();
        var nowUtc = DateTime.UtcNow;

        // 1. If explicit quote reference was supplied, validate it against immutable CatalogPricing records
        if (quoteId.HasValue && quoteId.Value != Guid.Empty)
        {
            var quote = await _quotes.GetByIdAsync(quoteId.Value, ct);
            if (quote == null || quote.TenantId != tenantId)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    "The referenced commercial price quote was not found."
                );
            }

            if (quote.OfferingId != offeringId)
            {
                return Error.Validation(
                    "OfferingMismatch",
                    $"The referenced quote is for offering {quote.OfferingId}, but requested offering is {offeringId}."
                );
            }

            if (quote.PartyId != partyId)
            {
                return Error.Validation(
                    "PayerMismatch",
                    $"The referenced quote is for party {quote.PartyId}, but requested party is {partyId}."
                );
            }

            if (quote.Status != PriceQuoteStatus.Active)
            {
                return Error.Conflict(
                    "QuoteInactive",
                    $"The referenced quote has status {quote.Status}; only Active quotes may be utilized."
                );
            }

            if (quote.ExpiresAtUtc < nowUtc)
            {
                return Error.Conflict(
                    "QuoteExpired",
                    "The commercial price quote has expired. Please calculate a fresh quote."
                );
            }

            if (
                !string.Equals(
                    quote.CurrencyCode,
                    normalizedCurrency,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return Error.Validation(
                    "CurrencyMismatch",
                    $"Quote currency {quote.CurrencyCode} does not match requested currency {normalizedCurrency}."
                );
            }

            // Reject client-altered prices (security invariant)
            if (clientPrice.HasValue && clientPrice.Value != quote.GrandTotal)
            {
                return Error.Conflict(
                    "PriceMismatch",
                    $"Client submitted price {clientPrice.Value} does not match authorized commercial quote {quote.GrandTotal}."
                );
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

        // 2. Authoritative resolution: resolve price from agreements or published price entries
        var agreements = await _agreements.GetByPartyAndOfferingAsync(partyId, offeringId, ct);
        var effectiveAgreement = agreements.FirstOrDefault(a =>
            a.EffectiveFromUtc <= nowUtc
            && (!a.EffectiveToUtc.HasValue || a.EffectiveToUtc.Value >= nowUtc)
            && string.Equals(a.CurrencyCode, normalizedCurrency, StringComparison.OrdinalIgnoreCase)
        );

        var effectiveEntries = await _priceEntries.GetEffectiveByOfferingAsync(
            offeringId,
            nowUtc,
            ct
        );
        var matchingEntry = effectiveEntries
            .Where(e =>
                string.Equals(
                    e.CurrencyCode,
                    normalizedCurrency,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            .OrderByDescending(e => e.Priority)
            .FirstOrDefault();

        if (effectiveAgreement == null && matchingEntry == null)
        {
            return Error.NotFound(
                "PriceDefinitionNotFound",
                $"No authoritative price definition found in CatalogPricing for offering {offeringId} and currency {normalizedCurrency}."
            );
        }

        var resolvedPrice = effectiveAgreement?.UnitPrice ?? matchingEntry!.UnitPrice;

        if (clientPrice.HasValue && clientPrice.Value != resolvedPrice)
        {
            return Error.Conflict(
                "PriceMismatch",
                $"Client submitted price {clientPrice.Value} does not match authoritative catalog price {resolvedPrice}."
            );
        }

        // Produce and persist a genuine, immutable PriceQuote
        var quoteNumber = $"QTE-{nowUtc:yyyyMMdd}-{Guid.NewGuid():N}"[..26];
        var newQuote = new PriceQuote
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            QuoteNumber = quoteNumber,
            CalculationIdempotencyKey =
                $"AUTO-{tenantId:N}-{offeringId:N}-{partyId:N}-{nowUtc:yyyyMMddHH}",
            OfferingId = offeringId,
            PartyId = partyId,
            Quantity = 1,
            RequestedStartUtc = nowUtc,
            RequestedEndUtc = nowUtc.AddMonths(1),
            CurrencyCode = normalizedCurrency,
            SubtotalAmount = resolvedPrice,
            DiscountAmount = 0m,
            TaxAmount = 0m,
            RoundingAdjustment = 0m,
            GrandTotal = resolvedPrice,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = nowUtc.AddDays(7),
        };

        await _quotes.AddAsync(newQuote, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new CatalogQuoteValidationDto(
            newQuote.Id,
            newQuote.OfferingId,
            newQuote.PartyId,
            newQuote.GrandTotal,
            newQuote.CurrencyCode,
            newQuote.ExpiresAtUtc,
            true
        );
    }
}
