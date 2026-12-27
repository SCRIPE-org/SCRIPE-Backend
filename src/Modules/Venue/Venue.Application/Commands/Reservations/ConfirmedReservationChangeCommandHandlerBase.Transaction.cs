using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Atomic capacity transfer and idempotency persistence helpers for <see cref="ConfirmedReservationChangeCommandHandlerBase"/>.
/// </summary>
public abstract partial class ConfirmedReservationChangeCommandHandlerBase
{
    private async Task<Result<ReservationLifecycleActionResult>> ExecuteTransferTransactionAsync(
        Guid tenantId,
        Reservation reservation,
        SchedulableResource target,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        Guid? priceQuoteId,
        string idempotencyKey,
        string operationName,
        string transitionCode,
        CapacityLedgerEntryReason ledgerReason,
        string actionName,
        string requestFingerprint,
        CancellationToken ct
    )
    {
        var targetInterval = new TimeInterval(targetStartUtc, targetEndUtc);
        var sourceResourceId = reservation.ResourceId;
        var sourceStartUtc = reservation.RequestedStartUtc;
        var sourceEndUtc = reservation.RequestedEndUtc;
        var sourcePriceSnapshotId = reservation.PriceSnapshotId;
        var correlationId = Guid.NewGuid();
        Guid? committedReplacementSnapshotId = null;
        var lostMoveRace = false;

        var txResult = await _uow.ExecuteInTransactionAsync<
            Result<ReservationLifecycleActionResult>
        >(
            async token =>
            {
                committedReplacementSnapshotId = null;
                lostMoveRace = false;

                var availability = await _availability.ResolveAsync(
                    target.Id,
                    targetInterval,
                    token
                );
                if (!availability.IsSuccess)
                {
                    return Result.Failure<ReservationLifecycleActionResult>(availability.Error);
                }
                var transfer = await _transfer.TryTransferAsync(
                    tenantId,
                    reservation,
                    target,
                    targetInterval,
                    availability.Value,
                    token
                );
                if (!transfer.IsSuccess)
                {
                    return Result.Failure<ReservationLifecycleActionResult>(transfer.Error);
                }
                if (!transfer.Value.Evaluation.IsAllowed)
                {
                    return ConflictRejectionMapper.ToError(transfer.Value.Evaluation, _l);
                }

                Guid? replacementSnapshotId = null;
                if (priceQuoteId.HasValue && _priceSnapshots is not null)
                {
                    var capture = await _priceSnapshots.CapturePendingAsync(
                        new PriceSnapshotCaptureRequest(
                            tenantId,
                            priceQuoteId.Value,
                            reservation.Id,
                            target.Id,
                            reservation.PayerContactId,
                            reservation.Quantity,
                            targetStartUtc,
                            targetEndUtc,
                            CreateCommercialCaptureKey(operationName, idempotencyKey),
                            _currentUser.Id
                        ),
                        token
                    );
                    if (!capture.IsSuccess)
                    {
                        return Result.Failure<ReservationLifecycleActionResult>(capture.Error);
                    }

                    replacementSnapshotId = capture.Value.PriceSnapshotId;
                }

                var moved = replacementSnapshotId.HasValue
                    ? await _reservations.TryUpdateConfirmedAllocationAndPriceSnapshotAsync(
                        reservation.Id,
                        sourceResourceId,
                        sourceStartUtc,
                        sourceEndUtc,
                        reservation.PriceSnapshotId!.Value,
                        target.Id,
                        targetStartUtc,
                        targetEndUtc,
                        replacementSnapshotId.Value,
                        token
                    )
                    : await _reservations.TryUpdateConfirmedAllocationAsync(
                        reservation.Id,
                        sourceResourceId,
                        sourceStartUtc,
                        sourceEndUtc,
                        target.Id,
                        targetStartUtc,
                        targetEndUtc,
                        token
                    );
                if (moved == 0)
                {
                    lostMoveRace = true;
                    return Error.Conflict(
                        ErrorCodes.ConcurrencyConflict,
                        _l["booking.changeOperationConcurrent"]
                    );
                }

                foreach (var key in transfer.Value.SourceBuckets)
                    await AddLedgerAsync(key, -reservation.Quantity, token);
                foreach (var key in transfer.Value.TargetBuckets)
                    await AddLedgerAsync(key, reservation.Quantity, token);

                reservation.ResourceId = target.Id;
                reservation.RequestedStartUtc = targetStartUtc;
                reservation.RequestedEndUtc = targetEndUtc;
                if (replacementSnapshotId.HasValue)
                    reservation.PriceSnapshotId = replacementSnapshotId;
                await _history.AddAsync(
                    new BookingStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ReservationId = reservation.Id,
                        FromStatus = ReservationStatus.Confirmed,
                        ToStatus = ReservationStatus.Confirmed,
                        TransitionCode = transitionCode,
                        ActorId = _currentUser.Id,
                        CorrelationId = correlationId,
                        ActorType = "Staff",
                    },
                    token
                );
                var result = Result.Success(
                    new ReservationLifecycleActionResult(
                        _ids.Encrypt(reservation.Id),
                        ReservationStatus.Confirmed.ToString()
                    )
                );
                var receipt = new ChangeIdempotencyReceipt(
                    IdempotencyFingerprintVersion,
                    requestFingerprint,
                    result.Value
                );
                await _idempotency.AddAsync(
                    BookingIdempotencyRecordMapper.ToRecord(
                        tenantId,
                        operationName,
                        idempotencyKey,
                        Result.Success(receipt)
                    ),
                    token
                );
                if (replacementSnapshotId.HasValue)
                    reservation.RecordCommercialSnapshotChanged(
                        sourcePriceSnapshotId!.Value,
                        target.FacilityResourceProfileId,
                        transitionCode,
                        _currentUser.Id
                    );

                committedReplacementSnapshotId = replacementSnapshotId;
                return result;

                async Task AddLedgerAsync(
                    ResourceBucketKey key,
                    int delta,
                    CancellationToken innerCt
                ) =>
                    await _ledger.AddAsync(
                        new CapacityLedgerEntry
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ResourceId = key.ResourceId,
                            ReservationId = reservation.Id,
                            BucketStartUtc = key.BucketStartUtc,
                            DeltaQuantity = delta,
                            Reason = ledgerReason,
                        },
                        innerCt
                    );
            },
            ct
        );

        if (lostMoveRace)
        {
            var winner = await _idempotency.GetAsync(operationName, idempotencyKey, ct);
            return winner is not null
                ? ReplayChange(
                    winner,
                    reservation.Id,
                    target.Id,
                    targetStartUtc,
                    targetEndUtc,
                    requestFingerprint,
                    reservation
                )
                : txResult;
        }

        if (txResult.IsSuccess)
        {
            if (committedReplacementSnapshotId.HasValue)
                await MarkPriceSnapshotBoundAsync(
                    tenantId,
                    committedReplacementSnapshotId.Value,
                    reservation.Id,
                    ct
                );
            _logger.LogInformation(
                "Reservation {Action} committed {TransitionCode}: reservation {ReservationId} tenant {TenantId} source {SourceResourceId} {SourceStartUtc}-{SourceEndUtc} target {TargetResourceId} {TargetStartUtc}-{TargetEndUtc} correlation {CorrelationId}.",
                actionName,
                transitionCode,
                reservation.Id,
                tenantId,
                sourceResourceId,
                sourceStartUtc,
                sourceEndUtc,
                target.Id,
                targetStartUtc,
                targetEndUtc,
                correlationId
            );
        }

        return txResult;
    }
}
