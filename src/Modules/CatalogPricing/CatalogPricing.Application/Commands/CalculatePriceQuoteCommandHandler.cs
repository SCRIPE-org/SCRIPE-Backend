using AstraFlow.Mediator;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using CatalogPricing.Domain.PricingEngine;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Server-authoritative minimum quote path. It evaluates published agreement rates and effective
/// price-book entries using the existing pure evaluator. Unmodelled conditional rules/discounts
/// fail closed rather than being guessed from arbitrary JSON.
/// </summary>
public sealed class CalculatePriceQuoteCommandHandler
    : IRequestHandler<CalculatePriceQuoteCommand, Result<PriceQuoteResponse>>
{
    private const string Permission = "catalog-pricing.calculate-quote.view";
    private readonly IOfferingRepository _offerings;
    private readonly IResourceRentalOfferingRepository _rentals;
    private readonly ICustomerAgreementRateRepository _agreements;
    private readonly IPricingRuleRepository _rules;
    private readonly IDiscountRuleRepository _discounts;
    private readonly IPriceEntryRepository _entries;
    private readonly ITaxCategoryRepository _taxes;
    private readonly IPriceQuoteRepository _quotes;
    private readonly IPriceQuoteLineRepository _quoteLines;
    private readonly ICatalogPricingUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IPartyReader _parties;
    private readonly ISchedulableResourceReader _resources;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;
    private readonly ILogger<CalculatePriceQuoteCommandHandler> _logger;

    public CalculatePriceQuoteCommandHandler(
        IOfferingRepository offerings,
        IResourceRentalOfferingRepository rentals,
        ICustomerAgreementRateRepository agreements,
        IPricingRuleRepository rules,
        IDiscountRuleRepository discounts,
        IPriceEntryRepository entries,
        ITaxCategoryRepository taxes,
        IPriceQuoteRepository quotes,
        IPriceQuoteLineRepository quoteLines,
        ICatalogPricingUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IPartyReader parties,
        ISchedulableResourceReader resources,
        CatalogPricingOperationalScopeGuard scope,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ILogger<CalculatePriceQuoteCommandHandler> logger
    )
    {
        _offerings = offerings;
        _rentals = rentals;
        _agreements = agreements;
        _rules = rules;
        _discounts = discounts;
        _entries = entries;
        _taxes = taxes;
        _quotes = quotes;
        _quoteLines = quoteLines;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _parties = parties;
        _resources = resources;
        _scope = scope;
        _clock = clock;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result<PriceQuoteResponse>> Handle(
        CalculatePriceQuoteCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["pricing.tenantRequired"]);
        if (!_currentUser.HasPermission(Permission))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["pricing.permissionDenied"]);

        var idempotencyKey = request.IdempotencyKey?.Trim();
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 120)
            return Error.Validation(ErrorCodes.Required, _l["pricing.idempotencyKeyInvalid"]);

        var offeringId = Decrypt(request.OfferingId);
        var resourceId = Decrypt(request.SchedulableResourceId);
        var partyId = Decrypt(request.PartyId);
        if (
            !offeringId.HasValue
            || !resourceId.HasValue
            || !partyId.HasValue
            || request.Quantity < 1
            || request.RequestedStartUtc.Kind != DateTimeKind.Utc
            || request.RequestedEndUtc.Kind != DateTimeKind.Utc
            || request.RequestedEndUtc <= request.RequestedStartUtc
            || request.ExpiresAtUtc.Kind != DateTimeKind.Utc
            || request.ExpiresAtUtc <= _clock.UtcNow
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["pricing.quoteInputInvalid"]);
        }

        var currency = request.CurrencyCode?.Trim().ToUpperInvariant();
        if (currency is null || currency.Length != 3 || !currency.All(char.IsLetter))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["pricing.currencyInvalid"]);

        var existing = await _quotes.GetByCalculationIdempotencyKeyAsync(idempotencyKey, ct);
        if (existing is not null)
        {
            return await ReplayExistingQuoteAsync(
                existing,
                tenantId.Value,
                offeringId.Value,
                resourceId.Value,
                partyId.Value,
                request,
                currency,
                ct
            );
        }

        var offering = await _offerings.GetByIdAsync(offeringId.Value, ct);
        var rental = offering is null ? null : await _rentals.GetByOfferingIdAsync(offering.Id, ct);
        if (
            offering is null
            || offering.IsDeleted
            || offering.Status != OfferingStatus.Published
            || rental is null
            || rental.IsDeleted
            || rental.ResourceId != resourceId.Value
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        }

        var resource = await _resources.GetByIdAsync(tenantId.Value, resourceId.Value, ct);
        if (!resource.IsSuccess || !resource.Value.IsPublished)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        var scoped = await _scope.EnsureCanAccessAsync(
            tenantId.Value,
            resource.Value.FacilityResourceProfileId,
            ct
        );
        if (!scoped.IsSuccess)
            return scoped.Error;

        var party = await _parties.GetByIdAsync(tenantId.Value, partyId.Value, ct);
        if (!party.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.partyNotFound"]);

        var durationMinutes = (request.RequestedEndUtc - request.RequestedStartUtc).TotalMinutes;
        if (
            (
                rental.MinDurationMinutes.HasValue
                && durationMinutes < rental.MinDurationMinutes.Value
            )
            || (
                rental.MaxDurationMinutes.HasValue
                && durationMinutes > rental.MaxDurationMinutes.Value
            )
            || (
                rental.IncrementMinutes.HasValue
                && durationMinutes % rental.IncrementMinutes.Value != 0
            )
        )
        {
            return Error.Validation(ErrorCodes.Range, _l["pricing.rentalDurationInvalid"]);
        }

        // Conditions are arbitrary persisted JSON with no typed evaluator. Using any such rule as
        // matched/unmatched would fabricate commercial truth, so block until a later typed-rule slice.
        if (
            (await _rules.GetByOfferingIdAsync(offering.Id, ct)).Count > 0
            || (await _discounts.GetByOfferingIdAsync(offering.Id, ct)).Count > 0
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.conditionalRulesUnsupported"]
            );
        }

        var pricingRequest = new PricingRequest(
            offering.Id,
            party.Value.PartyId,
            request.Quantity,
            new TimeInterval(request.RequestedStartUtc, request.RequestedEndUtc),
            currency,
            _clock.UtcNow
        );
        var agreements = (
            await _agreements.GetByPartyAndOfferingAsync(party.Value.PartyId, offering.Id, ct)
        )
            .Select(rate => new CandidateAgreementRate(
                rate.Id,
                rate.OfferingId,
                rate.PartyId,
                rate.UnitPrice,
                rate.CurrencyCode,
                rate.EffectiveFromUtc,
                rate.EffectiveToUtc
            ))
            .ToArray();
        var priceBooks = (
            await _entries.GetEffectiveByOfferingAsync(offering.Id, _clock.UtcNow, ct)
        )
            .Select(entry => new CandidatePriceBook(
                entry.PriceBookId,
                entry.PriceBookVersionId,
                entry.OfferingId,
                entry.Priority,
                entry.UnitPrice,
                entry.CurrencyCode,
                entry.EffectiveFromUtc,
                entry.EffectiveToUtc
            ))
            .ToArray();
        var calculation = PricingEvaluator.Evaluate(pricingRequest, agreements, [], priceBooks, []);
        if (!calculation.IsPriced)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["pricing.noApplicablePrice"]);

        var baseAmount = calculation.Amount!.Value;
        var tax = await CalculateTaxAsync(offering.TaxCategoryId, baseAmount, currency, ct);
        if (!tax.IsSuccess)
            return tax.Error;
        var quoteLines = BuildLines(calculation, tax.Value);
        var quote = new PriceQuote
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            QuoteNumber = await GenerateQuoteNumberAsync(ct),
            CalculationIdempotencyKey = idempotencyKey,
            OfferingId = offering.Id,
            SchedulableResourceId = resourceId.Value,
            PartyId = party.Value.PartyId,
            Quantity = request.Quantity,
            RequestedStartUtc = request.RequestedStartUtc,
            RequestedEndUtc = request.RequestedEndUtc,
            CurrencyCode = currency,
            SubtotalAmount = calculation.Subtotal!.Value,
            DiscountAmount = calculation.DiscountTotal!.Value,
            TaxAmount = tax.Value,
            RoundingAdjustment = calculation.RoundingAdjustment!.Value,
            GrandTotal = CurrencyPrecision.Round(baseAmount + tax.Value, currency),
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = request.ExpiresAtUtc,
        };

        await _quotes.AddAsync(quote, ct);
        foreach (var line in quoteLines)
        {
            await _quoteLines.AddAsync(
                new PriceQuoteLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    PriceQuoteId = quote.Id,
                    Description = line.Description,
                    LineType = line.LineType,
                    Amount = line.Amount,
                    SortOrder = line.SortOrder,
                },
                ct
            );
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            var replay = await _quotes.GetByCalculationIdempotencyKeyAsync(idempotencyKey, ct);
            if (replay is null)
                throw;

            return await ReplayExistingQuoteAsync(
                replay,
                tenantId.Value,
                offeringId.Value,
                resourceId.Value,
                partyId.Value,
                request,
                currency,
                ct
            );
        }

        _logger.LogInformation(
            "Price quote calculated. QuoteId={QuoteId} TenantId={TenantId} OfferingId={OfferingId} ResourceId={ResourceId} Currency={Currency} Total={Total}",
            quote.Id,
            tenantId.Value,
            offering.Id,
            resourceId.Value,
            currency,
            quote.GrandTotal
        );
        return ToResponse(
            quote,
            quoteLines
                .Select(line => new PriceQuoteLineResponse(
                    line.Description,
                    line.LineType,
                    line.Amount,
                    line.SortOrder
                ))
                .ToArray(),
            calculation.Trace,
            wasReplay: false
        );
    }

    private Guid? Decrypt(string encryptedId) => _ids.TryDecrypt(encryptedId);

    private async Task<Result<PriceQuoteResponse>> ReplayExistingQuoteAsync(
        PriceQuote existing,
        Guid tenantId,
        Guid offeringId,
        Guid resourceId,
        Guid partyId,
        CalculatePriceQuoteCommand request,
        string currency,
        CancellationToken ct
    )
    {
        if (
            existing.TenantId != tenantId
            || existing.IsDeleted
            || !existing.SchedulableResourceId.HasValue
        )
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

        // A durable receipt does not freeze caller authority. Resolve the persisted target and
        // reapply current tenant, publication, Party visibility, and operational-scope checks
        // before returning any quote lines or other replay data.
        var resource = await _resources.GetByIdAsync(
            tenantId,
            existing.SchedulableResourceId.Value,
            ct
        );
        if (!resource.IsSuccess || !resource.Value.IsPublished)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

        var scoped = await _scope.EnsureCanAccessAsync(
            tenantId,
            resource.Value.FacilityResourceProfileId,
            ct
        );
        if (!scoped.IsSuccess)
            return scoped.Error;

        var party = await _parties.GetByIdAsync(tenantId, existing.PartyId, ct);
        if (!party.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.partyNotFound"]);

        if (
            existing.OfferingId != offeringId
            || existing.SchedulableResourceId.Value != resourceId
            || existing.PartyId != partyId
            || existing.Quantity != request.Quantity
            || existing.RequestedStartUtc != request.RequestedStartUtc
            || existing.RequestedEndUtc != request.RequestedEndUtc
            || !string.Equals(existing.CurrencyCode, currency, StringComparison.Ordinal)
            || existing.ExpiresAtUtc != request.ExpiresAtUtc
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.quoteIdempotencyMismatch"]
            );
        }

        var existingLines = await _quoteLines.GetByQuoteIdAsync(existing.Id, ct);
        return ToResponse(existing, existingLines, [], wasReplay: true);
    }

    private async Task<Result<decimal>> CalculateTaxAsync(
        Guid? taxCategoryId,
        decimal amount,
        string currency,
        CancellationToken ct
    )
    {
        if (!taxCategoryId.HasValue)
            return 0m;
        var tax = await _taxes.GetByIdAsync(taxCategoryId.Value, ct);
        if (tax is null || tax.IsDeleted || tax.Status != TaxCategoryStatus.Active)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["pricing.taxUnavailable"]);

        var taxAmount = tax.IsInclusive
            ? amount - (amount / (1m + tax.RatePercentage))
            : amount * tax.RatePercentage;
        return CurrencyPrecision.Round(taxAmount, currency);
    }

    private static IReadOnlyList<QuoteLineDraft> BuildLines(
        PriceCalculation calculation,
        decimal taxAmount
    )
    {
        var lines = new List<QuoteLineDraft>
        {
            new(
                "Calculated base charge",
                PriceQuoteLineType.BaseCharge,
                calculation.Subtotal!.Value,
                1
            ),
        };
        if (calculation.DiscountTotal!.Value > 0m)
            lines.Add(
                new(
                    "Applied discount",
                    PriceQuoteLineType.Discount,
                    -calculation.DiscountTotal.Value,
                    lines.Count + 1
                )
            );
        if (taxAmount != 0m)
            lines.Add(new("Configured tax", PriceQuoteLineType.Tax, taxAmount, lines.Count + 1));
        if (calculation.RoundingAdjustment!.Value != 0m)
            lines.Add(
                new(
                    "Currency rounding adjustment",
                    PriceQuoteLineType.RoundingAdjustment,
                    calculation.RoundingAdjustment.Value,
                    lines.Count + 1
                )
            );
        return lines;
    }

    private async Task<string> GenerateQuoteNumberAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = $"QTE-{_clock.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..26];
            if (!await _quotes.QuoteNumberExistsAsync(candidate, ct))
                return candidate;
        }
        return $"QTE-{Guid.NewGuid():N}"[..26];
    }

    private PriceQuoteResponse ToResponse(
        PriceQuote quote,
        IReadOnlyList<PriceQuoteLine> lines,
        IReadOnlyList<PricingTraceEntry> trace,
        bool wasReplay
    ) =>
        ToResponse(
            quote,
            lines
                .Select(line => new PriceQuoteLineResponse(
                    line.Description,
                    line.LineType,
                    line.Amount,
                    line.SortOrder
                ))
                .ToArray(),
            trace,
            wasReplay
        );

    private PriceQuoteResponse ToResponse(
        PriceQuote quote,
        IReadOnlyList<PriceQuoteLineResponse> lines,
        IReadOnlyList<PricingTraceEntry> trace,
        bool wasReplay
    ) =>
        new(
            _ids.Encrypt(quote.Id),
            quote.QuoteNumber,
            _ids.Encrypt(quote.OfferingId),
            EncryptOptional(quote.SchedulableResourceId),
            _ids.Encrypt(quote.PartyId),
            quote.Quantity,
            quote.RequestedStartUtc,
            quote.RequestedEndUtc,
            quote.CurrencyCode,
            quote.SubtotalAmount,
            quote.DiscountAmount,
            quote.TaxAmount,
            quote.RoundingAdjustment,
            quote.GrandTotal,
            quote.Status,
            quote.ExpiresAtUtc,
            lines,
            trace
                .Select(item => new PriceQuoteTraceResponse(
                    item.Tier.ToString(),
                    item.Applied,
                    item.Reason,
                    item.Amount
                ))
                .ToArray(),
            wasReplay
        );

    private string? EncryptOptional(Guid? id) => id.HasValue ? _ids.Encrypt(id.Value) : null;

    private sealed record QuoteLineDraft(
        string Description,
        PriceQuoteLineType LineType,
        decimal Amount,
        int SortOrder
    );
}
