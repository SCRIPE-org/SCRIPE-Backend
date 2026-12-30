using CatalogPricing.Application.Abstractions;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Infrastructure.Services;

/// <summary>
/// Sovereign implementation of <see cref="ICatalogPricingContract"/> in CatalogPricing.Infrastructure.
/// Enforces commercial price authority: validates existing quotes or creates authoritative non-colliding
/// <see cref="PriceQuote"/> + <see cref="PriceQuoteLine"/> records from published offerings, agreement rates,
/// and active price book entries.
/// </summary>
public sealed class CatalogPricingContract : ICatalogPricingContract
{
    private readonly IPriceQuoteRepository _quotes;
    private readonly IPriceEntryRepository _priceEntries;
    private readonly ICustomerAgreementRateRepository _agreements;
    private readonly ICatalogPricingUnitOfWork _unitOfWork;
    private readonly IPriceQuoteLineRepository? _quoteLines;
    private readonly IOfferingRepository? _offerings;
    private readonly IFeatureChecker? _featureChecker;

    [ActivatorUtilitiesConstructor]
    public CatalogPricingContract(
        IPriceQuoteRepository quotes,
        IPriceEntryRepository priceEntries,
        ICustomerAgreementRateRepository agreements,
        ICatalogPricingUnitOfWork unitOfWork,
        IPriceQuoteLineRepository? quoteLines = null,
        IOfferingRepository? offerings = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _quotes = quotes;
        _priceEntries = priceEntries;
        _agreements = agreements;
        _unitOfWork = unitOfWork;
        _quoteLines = quoteLines;
        _offerings = offerings;
        _featureChecker = featureChecker;
    }

    public async Task<Result<CatalogQuoteValidationDto>> ValidateOrResolveQuoteAsync(
        Guid tenantId,
        Guid? quoteId,
        Guid offeringId,
        Guid contactId,
        string requestedCurrency,
        decimal? clientPrice,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || offeringId == Guid.Empty || contactId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.Required,
                "TenantId, OfferingId, and ContactId are required."
            );
        }

        if (
            _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(tenantId, "CatalogPricing.Enabled", ct)
        )
        {
            return Error.Forbidden(
                ErrorCodes.FeatureDisabled,
                "Catalog & Pricing module is disabled for this tenant."
            );
        }

        var normalizedCurrency = requestedCurrency?.Trim().ToUpperInvariant();
        if (
            string.IsNullOrWhiteSpace(normalizedCurrency)
            || normalizedCurrency.Length != 3
            || !normalizedCurrency.All(char.IsLetter)
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                "A valid three-letter ISO 4217 currency code is required for commercial pricing."
            );
        }
        var nowUtc = DateTime.UtcNow;

        if (quoteId.HasValue && quoteId.Value != Guid.Empty)
        {
            var quote = await _quotes.GetByIdAsync(quoteId.Value, ct);
            if (quote is null || quote.IsDeleted || quote.TenantId != tenantId)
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

            if (quote.ContactId != contactId)
            {
                return Error.Validation(
                    "PayerMismatch",
                    $"The referenced quote is for contact {quote.ContactId}, but requested contact is {contactId}."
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
                quote.ContactId,
                quote.GrandTotal,
                quote.CurrencyCode,
                quote.ExpiresAtUtc,
                true
            );
        }

        Offering? offering = null;
        if (_offerings is not null)
        {
            offering = await _offerings.GetByIdAsync(offeringId, ct);
            if (
                offering is null
                || offering.IsDeleted
                || offering.TenantId != tenantId
                || offering.Status != OfferingStatus.Published
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    $"No published offering found in CatalogPricing for offering {offeringId}."
                );
            }
        }

        var agreements = await _agreements.GetByContactAndOfferingAsync(contactId, offeringId, ct);
        var effectiveAgreement = agreements.FirstOrDefault(a =>
            !a.IsDeleted
            && a.EffectiveFromUtc <= nowUtc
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

        if (effectiveAgreement is null && matchingEntry is null)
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

        var quoteIdNew = Guid.NewGuid();
        var quoteNumber = $"QTE-{nowUtc:yyyyMMdd}-{quoteIdNew:N}"[..26];
        var newQuote = new PriceQuote
        {
            Id = quoteIdNew,
            TenantId = tenantId,
            QuoteNumber = quoteNumber,
            // Per-quote unique key (103 chars <= 120) prevents hourly collisions across multiple enrollments/orders.
            CalculationIdempotencyKey = $"AUTO-{tenantId:N}-{offeringId:N}-{quoteIdNew:N}",
            OfferingId = offeringId,
            ContactId = contactId,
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
            BranchId = offering?.BranchId,
            SiteId = offering?.SiteId,
            DepartmentId = offering?.DepartmentId,
        };

        await _quotes.AddAsync(newQuote, ct);
        if (_quoteLines is not null)
        {
            await _quoteLines.AddAsync(
                new PriceQuoteLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PriceQuoteId = quoteIdNew,
                    Description = effectiveAgreement is not null
                        ? "Customer agreement base rate"
                        : "Published catalog price entry",
                    LineType = PriceQuoteLineType.BaseCharge,
                    Amount = resolvedPrice,
                    SortOrder = 1,
                },
                ct
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return new CatalogQuoteValidationDto(
            newQuote.Id,
            newQuote.OfferingId,
            newQuote.ContactId,
            newQuote.GrandTotal,
            newQuote.CurrencyCode,
            newQuote.ExpiresAtUtc,
            true
        );
    }
}
