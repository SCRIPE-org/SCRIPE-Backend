using CatalogPricing.Application.Abstractions;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Services;

/// <summary>
/// Converts a still-valid quote into an immutable pending snapshot for the controlled RSB T06
/// workflow. RSB supplies only trusted reservation facts; this service never reads RSB tables.
/// </summary>
public sealed class PriceSnapshotCaptureService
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

    public PriceSnapshotCaptureService(
        IPriceQuoteRepository quotes,
        IPriceQuoteLineRepository quoteLines,
        IPriceSnapshotRepository snapshots,
        IPriceSnapshotLineRepository snapshotLines,
        IResourceRentalOfferingRepository rentalOfferings,
        IOfferingRepository offerings,
        ICatalogPricingUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<PriceSnapshotCaptureService> logger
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
    }

    public async Task<Result<PriceSnapshotCaptureResult>> CapturePendingAsync(
        PriceSnapshotCaptureRequest request,
        CancellationToken ct = default
    )
    {
        if (
            request.TenantId == Guid.Empty
            || request.PriceQuoteId == Guid.Empty
            || request.ReservationId == Guid.Empty
            || request.ResourceId == Guid.Empty
            || request.PayerPartyId == Guid.Empty
            || request.Quantity < 1
            || request.RequestedEndUtc <= request.RequestedStartUtc
            || string.IsNullOrWhiteSpace(request.IdempotencyKey)
            || request.IdempotencyKey.Length > 120
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["pricing.snapshotInputInvalid"]
            );
        }

        var normalizedIdempotencyKey = request.IdempotencyKey.Trim();
        var existing = await _snapshots.GetByCaptureIdempotencyKeyAsync(
            request.TenantId,
            normalizedIdempotencyKey,
            ct
        );
        if (existing is not null)
        {
            if (!MatchesCaptureIntent(existing, request))
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["pricing.snapshotIdempotencyConflict"]
                );

            return new PriceSnapshotCaptureResult(existing.Id, WasIdempotentReplay: true);
        }

        var quote = await _quotes.GetByIdAsync(request.PriceQuoteId, ct);
        if (
            quote is null
            || quote.IsDeleted
            || quote.Status != PriceQuoteStatus.Active
            || quote.ExpiresAtUtc <= DateTime.UtcNow
        )
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.quoteUnavailableForSnapshot"]
            );

        if (
            quote.PartyId != request.PayerPartyId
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
            || offering.Status != OfferingStatus.Published
            || quote.SchedulableResourceId != request.ResourceId
            || rental is null
            || rental.IsDeleted
            || rental.ResourceId != request.ResourceId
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

        var snapshot = new PriceSnapshot
        {
            Id = Guid.NewGuid(),
            TenantId = request.TenantId,
            PriceQuoteId = quote.Id,
            OfferingId = quote.OfferingId,
            ReservationId = request.ReservationId,
            ResourceId = request.ResourceId,
            PayerPartyId = request.PayerPartyId,
            Quantity = request.Quantity,
            RequestedStartUtc = request.RequestedStartUtc,
            RequestedEndUtc = request.RequestedEndUtc,
            CurrencyCode = quote.CurrencyCode,
            SubtotalAmount = quote.SubtotalAmount,
            DiscountAmount = quote.DiscountAmount,
            TaxAmount = quote.TaxAmount,
            RoundingAdjustment = quote.RoundingAdjustment,
            GrandTotal = quote.GrandTotal,
            CaptureIdempotencyKey = normalizedIdempotencyKey,
            Status = PriceSnapshotStatus.PendingBinding,
            CapturedAtUtc = DateTime.UtcNow,
        };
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
        catch (DbUpdateException)
        {
            var replay = await _snapshots.GetByCaptureIdempotencyKeyAsync(
                request.TenantId,
                normalizedIdempotencyKey,
                ct
            );
            if (replay is not null && MatchesCaptureIntent(replay, request))
                return new PriceSnapshotCaptureResult(replay.Id, WasIdempotentReplay: true);

            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.snapshotIdempotencyConflict"]
            );
        }

        _logger.LogInformation(
            "Price snapshot captured pending booking bind. SnapshotId={SnapshotId} TenantId={TenantId} ReservationId={ReservationId} QuoteId={QuoteId}",
            snapshot.Id,
            request.TenantId,
            request.ReservationId,
            quote.Id
        );
        return new PriceSnapshotCaptureResult(snapshot.Id, WasIdempotentReplay: false);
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

        // The snapshot is the immutable commercial evidence. The quote's lifecycle is advanced in
        // the same Catalog transaction only after RSB has committed T06 and called this method;
        // capture alone deliberately leaves the quote Active because its booking may still lose a
        // later RSB CAS. A quote may pass its wall-clock expiry between capture and this call, but
        // that does not invalidate the already captured, still-valid-at-capture commercial fact.
        var quote = await _quotes.GetByIdAsync(snapshot.PriceQuoteId, ct);
        if (quote is null || quote.IsDeleted || quote.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.snapshotNotFound"]);

        snapshot.Status = PriceSnapshotStatus.Bound;
        snapshot.BoundAtUtc = DateTime.UtcNow;
        snapshot.BoundByActorId = actorId;
        quote.Status = PriceQuoteStatus.Converted;
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Price snapshot bound to confirmed reservation. SnapshotId={SnapshotId} TenantId={TenantId} ReservationId={ReservationId}",
            priceSnapshotId,
            tenantId,
            reservationId
        );
        return Result.Success();
    }

    public async Task<Result<ConfirmedPriceSnapshotSummary>> GetConfirmedAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        CancellationToken ct = default
    )
    {
        var snapshot = await _snapshots.GetByIdAsync(priceSnapshotId, ct);
        if (
            snapshot is null
            || snapshot.IsDeleted
            || snapshot.TenantId != tenantId
            || snapshot.Status != PriceSnapshotStatus.Bound
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.snapshotNotFound"]);
        }

        return new ConfirmedPriceSnapshotSummary(
            snapshot.Id,
            tenantId,
            snapshot.ReservationId,
            snapshot.ResourceId,
            snapshot.PayerPartyId,
            snapshot.CurrencyCode,
            snapshot.GrandTotal,
            IsBound: true
        );
    }

    public async Task<Result<ConfirmedPriceSnapshotDetail>> GetConfirmedDetailAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        CancellationToken ct = default
    )
    {
        var summary = await GetConfirmedAsync(tenantId, priceSnapshotId, ct);
        if (!summary.IsSuccess)
            return summary.Error;

        var snapshot = await _snapshots.GetByIdAsync(priceSnapshotId, ct);
        if (snapshot is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.snapshotNotFound"]);

        var lines = await _snapshotLines.GetBySnapshotIdAsync(priceSnapshotId, ct);
        if (lines.Count == 0)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["pricing.quoteLinesRequired"]);

        return new ConfirmedPriceSnapshotDetail(
            summary.Value,
            snapshot.SubtotalAmount,
            snapshot.DiscountAmount,
            snapshot.TaxAmount,
            snapshot.RoundingAdjustment,
            lines
                .Select(line => new ConfirmedPriceSnapshotLine(
                    line.Id,
                    line.Description,
                    ToCommercialLineKind(line.LineType),
                    line.Amount,
                    line.SortOrder
                ))
                .ToArray()
        );
    }

    private static CommercialSnapshotLineKind ToCommercialLineKind(PriceQuoteLineType lineType) =>
        lineType switch
        {
            PriceQuoteLineType.BaseCharge => CommercialSnapshotLineKind.Charge,
            PriceQuoteLineType.Discount => CommercialSnapshotLineKind.Discount,
            PriceQuoteLineType.Tax => CommercialSnapshotLineKind.Tax,
            PriceQuoteLineType.RoundingAdjustment => CommercialSnapshotLineKind.RoundingAdjustment,
            PriceQuoteLineType.Fee => CommercialSnapshotLineKind.Fee,
            _ => throw new ArgumentOutOfRangeException(
                nameof(lineType),
                lineType,
                "Unknown commercial line kind."
            ),
        };

    private static bool MatchesCaptureIntent(
        PriceSnapshot snapshot,
        PriceSnapshotCaptureRequest request
    ) =>
        snapshot.TenantId == request.TenantId
        && snapshot.PriceQuoteId == request.PriceQuoteId
        && snapshot.ReservationId == request.ReservationId
        && snapshot.ResourceId == request.ResourceId
        && snapshot.PayerPartyId == request.PayerPartyId
        && snapshot.Quantity == request.Quantity
        && snapshot.RequestedStartUtc == request.RequestedStartUtc
        && snapshot.RequestedEndUtc == request.RequestedEndUtc;
}
