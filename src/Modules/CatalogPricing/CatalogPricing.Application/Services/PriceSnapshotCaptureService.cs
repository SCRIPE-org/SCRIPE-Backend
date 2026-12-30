using CatalogPricing.Application.Abstractions;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Services;

/// <summary>
/// Converts a still-valid quote into an immutable pending snapshot for controlled commercial
/// confirmation workflows, validating source provenance fail-closed via <see cref="IEntityTypeRegistry"/>.
/// </summary>
public sealed partial class PriceSnapshotCaptureService
    : IPriceSnapshotCaptureService,
        IPriceSnapshotFinanceReader
{
    private readonly IPriceQuoteRepository _quotes;
    private readonly IPriceQuoteLineRepository _quoteLines;
    private readonly IPriceSnapshotRepository _snapshots;
    private readonly IPriceSnapshotLineRepository _snapshotLines;
    private readonly IResourceRentalOfferingRepository _rentalOfferings;
    private readonly IOfferingRepository _offerings;
    private readonly ICatalogPricingUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ILogger<PriceSnapshotCaptureService> _logger;
    private readonly IEntityTypeRegistry? _entityTypes;
    private readonly IFeatureChecker? _featureChecker;

    [ActivatorUtilitiesConstructor]
    public PriceSnapshotCaptureService(
        IPriceQuoteRepository quotes,
        IPriceQuoteLineRepository quoteLines,
        IPriceSnapshotRepository snapshots,
        IPriceSnapshotLineRepository snapshotLines,
        IResourceRentalOfferingRepository rentalOfferings,
        IOfferingRepository offerings,
        ICatalogPricingUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<PriceSnapshotCaptureService> logger,
        IEntityTypeRegistry? entityTypes = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _quotes = quotes;
        _quoteLines = quoteLines;
        _snapshots = snapshots;
        _snapshotLines = snapshotLines;
        _rentalOfferings = rentalOfferings;
        _offerings = offerings;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _logger = logger;
        _entityTypes = entityTypes;
        _featureChecker = featureChecker;
    }

    public async Task<Result<PriceSnapshotCaptureResult>> CapturePendingAsync(
        PriceSnapshotCaptureRequest request,
        CancellationToken ct = default
    )
    {
        var inputValidation = ValidateCaptureRequest(request, out var normalizedSourceTypeKey);
        if (inputValidation is not null)
            return inputValidation;

        if (
            _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(request.TenantId, "CatalogPricing.Enabled", ct)
        )
        {
            return Error.Forbidden(ErrorCodes.FeatureDisabled, _l["pricing.featureDisabled"]);
        }

        var normalizedIdempotencyKey = request.IdempotencyKey.Trim();
        var existing = await _snapshots.GetByCaptureIdempotencyKeyAsync(
            request.TenantId,
            normalizedIdempotencyKey,
            ct
        );
        if (existing is not null)
        {
            return MatchesCaptureIntent(existing, request, normalizedSourceTypeKey)
                ? new PriceSnapshotCaptureResult(
                    existing.Id,
                    WasIdempotentReplay: true,
                    existing.CurrencyCode,
                    existing.GrandTotal
                )
                : Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["pricing.snapshotIdempotencyConflict"]
                );
        }

        var quote = await _quotes.GetByIdAsync(request.PriceQuoteId, ct);
        if (
            quote is null
            || quote.IsDeleted
            || quote.TenantId != request.TenantId
            || quote.Status != PriceQuoteStatus.Active
            || quote.ExpiresAtUtc <= DateTime.UtcNow
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.quoteUnavailableForSnapshot"]
            );
        }

        if (
            quote.ContactId != request.PayerContactId
            || quote.Quantity != request.Quantity
            || quote.RequestedStartUtc != request.RequestedStartUtc
            || quote.RequestedEndUtc != request.RequestedEndUtc
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.quoteDoesNotMatchReservation"]
            );
        }

        var offering = await _offerings.GetByIdAsync(quote.OfferingId, ct);
        var rental = await _rentalOfferings.GetByOfferingIdAsync(quote.OfferingId, ct);
        if (
            offering is null
            || offering.IsDeleted
            || offering.TenantId != request.TenantId
            || offering.Status != OfferingStatus.Published
            || !MatchesTargetResource(quote, rental, request.ResourceId, normalizedSourceTypeKey)
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.quoteDoesNotMatchReservation"]
            );
        }

        var quoteLines = await _quoteLines.GetByQuoteIdAsync(quote.Id, ct);
        if (quoteLines.Count == 0)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["pricing.quoteLinesRequired"]);

        var snapshot = BuildSnapshot(
            request,
            quote,
            offering,
            normalizedIdempotencyKey,
            normalizedSourceTypeKey
        );
        await _snapshots.AddAsync(snapshot, ct);

        foreach (var quoteLine in quoteLines)
        {
            await _snapshotLines.AddAsync(
                new PriceSnapshotLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = request.TenantId,
                    PriceSnapshotId = snapshot.Id,
                    Description = quoteLine.Description,
                    LineType = quoteLine.LineType,
                    Amount = quoteLine.Amount,
                    SortOrder = quoteLine.SortOrder,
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
            var replay = await _snapshots.GetByCaptureIdempotencyKeyAsync(
                request.TenantId,
                normalizedIdempotencyKey,
                ct
            );
            if (
                replay is not null
                && MatchesCaptureIntent(replay, request, normalizedSourceTypeKey)
            )
                return new PriceSnapshotCaptureResult(
                    replay.Id,
                    WasIdempotentReplay: true,
                    replay.CurrencyCode,
                    replay.GrandTotal
                );

            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.snapshotIdempotencyConflict"]
            );
        }

        _logger.LogInformation(
            "Price snapshot captured. SnapshotId={SnapshotId} TenantId={TenantId} ReservationId={ReservationId} QuoteId={QuoteId}",
            snapshot.Id,
            request.TenantId,
            request.ReservationId,
            quote.Id
        );
        return new PriceSnapshotCaptureResult(
            snapshot.Id,
            WasIdempotentReplay: false,
            snapshot.CurrencyCode,
            snapshot.GrandTotal
        );
    }

    public async Task<Result> MarkBoundAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        Guid reservationId,
        Guid? actorId,
        CancellationToken ct = default
    )
    {
        var snapshot = await _snapshots.GetByIdAsync(priceSnapshotId, ct);
        if (
            snapshot is null
            || snapshot.IsDeleted
            || snapshot.TenantId != tenantId
            || snapshot.ReservationId != reservationId
        )
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.snapshotNotFound"]);
        if (snapshot.Status == PriceSnapshotStatus.Bound)
            return Result.Success();
        if (snapshot.Status != PriceSnapshotStatus.PendingBinding)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["pricing.snapshotCannotBind"]);

        var quote = await _quotes.GetByIdAsync(snapshot.PriceQuoteId, ct);
        if (quote is null || quote.IsDeleted || quote.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.snapshotNotFound"]);

        snapshot.Status = PriceSnapshotStatus.Bound;
        snapshot.BoundAtUtc = DateTime.UtcNow;
        snapshot.BoundByActorId = actorId;
        quote.Status = PriceQuoteStatus.Converted;
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Price snapshot bound. SnapshotId={SnapshotId} TenantId={TenantId} ReservationId={ReservationId}",
            priceSnapshotId,
            tenantId,
            reservationId
        );
        return Result.Success();
    }
}
