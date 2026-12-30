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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Server-authoritative commercial quote calculation handler. Supports both Venue rental
/// offerings and generic non-Venue offerings, enforces operational scope + provenance checks,
/// and applies honest feature-gated deterministic evaluation of unconditional rules/discounts
/// while failing closed on unmodeled conditional JSON predicates.
/// </summary>
public sealed partial class CalculatePriceQuoteCommandHandler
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
    private readonly IContactReader _contacts;
    private readonly ISchedulableResourceReader? _resources;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;
    private readonly ILogger<CalculatePriceQuoteCommandHandler> _logger;
    private readonly IEntityTypeRegistry? _entityTypes;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IBranchReader? _branches;
    private readonly ISiteReader? _sites;
    private readonly IDepartmentReader? _departments;

    [ActivatorUtilitiesConstructor]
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
        IContactReader contacts,
        CatalogPricingOperationalScopeGuard scope,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ILogger<CalculatePriceQuoteCommandHandler> logger,
        ISchedulableResourceReader? resources = null,
        IEntityTypeRegistry? entityTypes = null,
        IFeatureChecker? featureChecker = null,
        IBranchReader? branches = null,
        ISiteReader? sites = null,
        IDepartmentReader? departments = null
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
        _contacts = contacts;
        _scope = scope;
        _clock = clock;
        _l = localizer;
        _logger = logger;
        _resources = resources;
        _entityTypes = entityTypes;
        _featureChecker = featureChecker;
        _branches = branches;
        _sites = sites;
        _departments = departments;
    }

    /// <summary>Compatibility constructor for existing unit test suites.</summary>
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
        IContactReader contacts,
        ISchedulableResourceReader resources,
        CatalogPricingOperationalScopeGuard scope,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ILogger<CalculatePriceQuoteCommandHandler> logger
    )
        : this(
            offerings,
            rentals,
            agreements,
            rules,
            discounts,
            entries,
            taxes,
            quotes,
            quoteLines,
            unitOfWork,
            currentUser,
            ids,
            contacts,
            scope,
            clock,
            localizer,
            logger,
            resources,
            null,
            null,
            null,
            null,
            null
        ) { }

    public async Task<Result<PriceQuoteResponse>> Handle(
        CalculatePriceQuoteCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["pricing.tenantRequired"]);
        if (!_currentUser.HasPermission(Permission))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["pricing.permissionDenied"]);

        var idempotencyKey = request.IdempotencyKey?.Trim();
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 120)
            return Error.Validation(ErrorCodes.Required, _l["pricing.idempotencyKeyInvalid"]);

        if (!TryParseQuoteInputs(request, out var parsed, out var inputError))
            return inputError!;

        var existing = await _quotes.GetByCalculationIdempotencyKeyAsync(idempotencyKey, ct);
        if (existing is not null)
            return await ReplayExistingQuoteAsync(existing, tenantId.Value, request, parsed, ct);

        var offering = await _offerings.GetByIdAsync(parsed.OfferingId, ct);
        if (
            offering is null
            || offering.IsDeleted
            || offering.TenantId != tenantId.Value
            || offering.Status != OfferingStatus.Published
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        }

        var targetCheck = await ValidateTargetAndScopeAsync(
            tenantId.Value,
            offering,
            request,
            parsed,
            ct
        );
        if (!targetCheck.IsSuccess)
            return targetCheck.Error;

        var resolvedTarget = targetCheck.Value;

        var contact = await _contacts.GetByIdAsync(tenantId.Value, parsed.ContactId, ct);
        if (!contact.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.contactNotFound"]);

        var evalResult = await EvaluateQuoteAsync(tenantId.Value, offering, request, parsed, ct);
        if (!evalResult.IsSuccess)
            return evalResult.Error;

        var (calculation, taxAmount, quoteLines) = evalResult.Value;
        var baseAmount = calculation.Amount!.Value;
        var quote = new PriceQuote
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            QuoteNumber = await GenerateQuoteNumberAsync(ct),
            CalculationIdempotencyKey = idempotencyKey,
            OfferingId = offering.Id,
            SchedulableResourceId = parsed.ResourceId,
            ContactId = contact.Value.ContactId,
            Quantity = request.Quantity,
            RequestedStartUtc = request.RequestedStartUtc,
            RequestedEndUtc = request.RequestedEndUtc,
            CurrencyCode = parsed.CurrencyCode,
            SubtotalAmount = calculation.Subtotal!.Value,
            DiscountAmount = calculation.DiscountTotal!.Value,
            TaxAmount = taxAmount,
            RoundingAdjustment = calculation.RoundingAdjustment!.Value,
            GrandTotal = CurrencyPrecision.Round(baseAmount + taxAmount, parsed.CurrencyCode),
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = request.ExpiresAtUtc,
            BranchId = resolvedTarget.BranchId,
            SiteId = resolvedTarget.SiteId,
            DepartmentId = resolvedTarget.DepartmentId,
            FacilityResourceProfileId = resolvedTarget.FacilityResourceProfileId,
            SourceEntityTypeKey = parsed.SourceEntityTypeKey,
            SourceEntityId = parsed.SourceEntityId,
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
        catch (Exception ex) when (_unitOfWork.IsWriteConflict(ex))
        {
            var replay = await _quotes.GetByCalculationIdempotencyKeyAsync(idempotencyKey, ct);
            if (replay is null)
                throw;

            return await ReplayExistingQuoteAsync(replay, tenantId.Value, request, parsed, ct);
        }

        _logger.LogInformation(
            "Price quote calculated. QuoteId={QuoteId} TenantId={TenantId} OfferingId={OfferingId} ResourceId={ResourceId} Currency={Currency} Total={Total}",
            quote.Id,
            tenantId.Value,
            offering.Id,
            parsed.ResourceId,
            parsed.CurrencyCode,
            quote.GrandTotal
        );

        return ToResponse(quote, quoteLines, calculation.Trace, wasReplay: false);
    }
}
