using AstraFlow.Mediator;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Dedicated privileged price override path. Supports both Venue rental quotes and generic
/// non-Venue offering quotes, applying gross manual adjustments with operational scope checks.
/// </summary>
public sealed partial class OverridePriceQuoteCommandHandler
    : IRequestHandler<OverridePriceQuoteCommand, Result<PriceQuoteOverrideResponse>>
{
    private const string Permission = "catalog-pricing.override-price.manage";

    private readonly IPriceQuoteRepository _quotes;
    private readonly IPriceQuoteLineRepository _quoteLines;
    private readonly IPriceQuoteOverrideRepository _overrides;
    private readonly ISchedulableResourceReader? _resources;
    private readonly IOfferingRepository? _offerings;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly ICatalogPricingUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;
    private readonly ILogger<OverridePriceQuoteCommandHandler> _logger;

    [ActivatorUtilitiesConstructor]
    public OverridePriceQuoteCommandHandler(
        IPriceQuoteRepository quotes,
        IPriceQuoteLineRepository quoteLines,
        IPriceQuoteOverrideRepository overrides,
        CatalogPricingOperationalScopeGuard scope,
        ICatalogPricingUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ILogger<OverridePriceQuoteCommandHandler> logger,
        ISchedulableResourceReader? resources = null,
        IOfferingRepository? offerings = null
    )
    {
        _quotes = quotes;
        _quoteLines = quoteLines;
        _overrides = overrides;
        _scope = scope;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _clock = clock;
        _l = localizer;
        _logger = logger;
        _resources = resources;
        _offerings = offerings;
    }

    /// <summary>Compatibility constructor for existing unit test suites.</summary>
    public OverridePriceQuoteCommandHandler(
        IPriceQuoteRepository quotes,
        IPriceQuoteLineRepository quoteLines,
        IPriceQuoteOverrideRepository overrides,
        ISchedulableResourceReader resources,
        CatalogPricingOperationalScopeGuard scope,
        ICatalogPricingUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ILogger<OverridePriceQuoteCommandHandler> logger
    )
        : this(
            quotes,
            quoteLines,
            overrides,
            scope,
            unitOfWork,
            currentUser,
            ids,
            clock,
            localizer,
            logger,
            resources,
            null
        ) { }

    public async Task<Result<PriceQuoteOverrideResponse>> Handle(
        OverridePriceQuoteCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        if (!_currentUser.HasPermission(Permission))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["pricing.overridePermissionDenied"]);
        if (!_currentUser.Id.HasValue)
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                _l["pricing.overrideActorRequired"]
            );

        var quoteId = _ids.TryDecrypt(request.PriceQuoteId);
        if (!quoteId.HasValue || quoteId.Value == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["pricing.overrideInputInvalid"]);
        var reason = request.Reason?.Trim();
        var idempotencyKey = request.IdempotencyKey?.Trim();
        if (
            request.AdjustmentAmount == 0m
            || string.IsNullOrWhiteSpace(reason)
            || reason.Length > 500
            || string.IsNullOrWhiteSpace(idempotencyKey)
            || idempotencyKey.Length > 120
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["pricing.overrideInputInvalid"]
            );
        }

        var replay = await _overrides.GetByIdempotencyKeyAsync(idempotencyKey, ct);
        if (replay is not null)
        {
            if (
                replay.PriceQuoteId != quoteId.Value
                || replay.AdjustmentAmount != request.AdjustmentAmount
                || !string.Equals(replay.Reason, reason, StringComparison.Ordinal)
            )
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["pricing.overrideIdempotencyMismatch"]
                );
            }

            return ToResponse(replay, _ids, wasReplay: true);
        }

        var quote = await _quotes.GetByIdAsync(quoteId.Value, ct);
        if (
            quote is null
            || quote.IsDeleted
            || quote.TenantId != tenantId.Value
            || quote.Status != PriceQuoteStatus.Active
            || quote.ExpiresAtUtc <= _clock.UtcNow
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.quoteUnavailableForSnapshot"]);
        }

        var scopeAuthorized = await AuthorizeQuoteScopeAsync(tenantId.Value, quote, ct);
        if (!scopeAuthorized.IsSuccess)
            return scopeAuthorized.Error;

        var existingForQuote = await _overrides.GetByQuoteIdAsync(quote.Id, ct);
        if (existingForQuote is not null)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.quoteAlreadyOverridden"]
            );

        var newTotal = quote.GrandTotal + request.AdjustmentAmount;
        if (newTotal < 0m)
            return Error.Validation(ErrorCodes.Range, _l["pricing.overrideWouldMakeTotalNegative"]);

        var @override = new PriceQuoteOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PriceQuoteId = quote.Id,
            OriginalGrandTotal = quote.GrandTotal,
            AdjustmentAmount = request.AdjustmentAmount,
            OverriddenGrandTotal = newTotal,
            Reason = reason,
            ActorId = _currentUser.Id.Value,
            AppliedAtUtc = _clock.UtcNow,
            IdempotencyKey = idempotencyKey,
        };
        quote.GrandTotal = newTotal;
        await _overrides.AddAsync(@override, ct);
        await _quoteLines.AddAsync(
            new PriceQuoteLine
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                PriceQuoteId = quote.Id,
                Description = "Manual operator price adjustment",
                LineType = PriceQuoteLineType.ManualAdjustment,
                Amount = request.AdjustmentAmount,
                SortOrder = (await _quoteLines.GetByQuoteIdAsync(quote.Id, ct)).Count + 1,
            },
            ct
        );

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            var concurrentReplay = await _overrides.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            if (
                concurrentReplay is not null
                && concurrentReplay.PriceQuoteId == quote.Id
                && concurrentReplay.AdjustmentAmount == request.AdjustmentAmount
                && concurrentReplay.Reason == reason
            )
            {
                return ToResponse(concurrentReplay, _ids, wasReplay: true);
            }
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.quoteAlreadyOverridden"]
            );
        }

        _logger.LogInformation(
            "Price quote overridden. TenantId={TenantId} QuoteId={QuoteId} OverrideId={OverrideId} ActorId={ActorId} AdjustmentAmount={AdjustmentAmount} NewGrandTotal={NewGrandTotal}",
            tenantId.Value,
            quote.Id,
            @override.Id,
            _currentUser.Id.Value,
            request.AdjustmentAmount,
            newTotal
        );
        return ToResponse(@override, _ids, wasReplay: false);
    }
}
