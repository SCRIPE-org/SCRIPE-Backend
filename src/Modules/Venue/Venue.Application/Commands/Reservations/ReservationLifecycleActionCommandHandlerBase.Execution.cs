using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Transactional status transition and capacity release helpers for <see cref="ReservationLifecycleActionCommandHandlerBase"/>.
/// </summary>
public abstract partial class ReservationLifecycleActionCommandHandlerBase
{
    private async Task<Result<ReservationLifecycleActionResult>> ExecuteTransitionTransactionAsync(
        Guid tenantId,
        Reservation reservation,
        string idempotencyKey,
        string? normalizedReason,
        string requestFingerprint,
        TransitionDefinition transition,
        CancellationToken ct
    )
    {
        var correlationId = Guid.NewGuid();
        var lostTransitionRace = false;

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<
            Result<ReservationLifecycleActionResult>
        >(
            async token =>
            {
                lostTransitionRace = false;

                // The guarded UPDATE is the linearization point. All later side effects share this RSB
                // transaction, so a loser writes no history, idempotency, or capacity ledger entry.
                var transitioned = await _reservationRepository.TryTransitionStatusAsync(
                    reservation.Id,
                    transition.FromStatus,
                    transition.ToStatus,
                    token
                );

                if (transitioned == 0)
                {
                    lostTransitionRace = true;
                    return Error.Conflict(
                        ErrorCodes.ConcurrencyConflict,
                        _l[transition.ConcurrentUpdateResourceKey]
                    );
                }

                // ExecuteUpdate bypasses the change tracker. Realign the tracked aggregate through the
                // canonical domain guard, never through a second mutable lifecycle authority.
                reservation.TransitionTo(transition.ToStatus);

                if (transition.CapacityReleaseReason.HasValue)
                {
                    var releaseResult = await ReleaseCapacityAsync(
                        tenantId,
                        reservation,
                        transition.CapacityReleaseReason.Value,
                        transition.ActionName,
                        correlationId,
                        token
                    );
                    if (!releaseResult.IsSuccess)
                    {
                        return Result.Failure<ReservationLifecycleActionResult>(
                            releaseResult.Error
                        );
                    }
                }

                await _historyRepository.AddAsync(
                    new BookingStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ReservationId = reservation.Id,
                        FromStatus = transition.FromStatus,
                        ToStatus = transition.ToStatus,
                        TransitionCode = transition.TransitionCode,
                        ActorId = _currentUser.Id,
                        ActorType = "Staff",
                        Reason = transition.RequiresReason ? normalizedReason : null,
                        CorrelationId = correlationId,
                    },
                    token
                );

                var successResult = Result.Success(
                    new ReservationLifecycleActionResult(
                        _idEncryption.Encrypt(reservation.Id),
                        transition.ToStatus.ToString()
                    )
                );
                var receipt = new LifecycleActionIdempotencyReceipt(
                    IdempotencyFingerprintVersion,
                    requestFingerprint,
                    successResult.Value
                );

                await _idempotencyRepository.AddAsync(
                    BookingIdempotencyRecordMapper.ToRecord(
                        tenantId,
                        transition.OperationName,
                        idempotencyKey,
                        Result.Success(receipt)
                    ),
                    token
                );

                return successResult;
            },
            ct
        );

        if (lostTransitionRace)
        {
            // Two simultaneous deliveries bearing the same key are one logical operation. The
            // losing CAS has normally waited for the winner's transaction, so after rollback
            // its success record is visible and can be replayed instead of misreported as a
            // conflict. A different-key loser has no matching record and receives the explicit
            // concurrency taxonomy below.
            var winningRecord = await _idempotencyRepository.GetAsync(
                transition.OperationName,
                idempotencyKey,
                ct
            );
            if (winningRecord is not null)
            {
                _logger.LogInformation(
                    "Reservation {ActionName} concurrent delivery replayed committed result for "
                        + "tenant {TenantId} (correlation {CorrelationId}).",
                    transition.ActionName,
                    tenantId,
                    correlationId
                );
                return ReplayLifecycleAction(winningRecord, reservation.Id, requestFingerprint);
            }

            _logger.LogInformation(
                "Reservation {ActionName} lost lifecycle CAS for reservation {ReservationId} tenant "
                    + "{TenantId} (correlation {CorrelationId}).",
                transition.ActionName,
                reservation.Id,
                tenantId,
                correlationId
            );
            return txResult;
        }

        if (txResult.IsSuccess)
        {
            _logger.LogInformation(
                "Reservation {ActionName} committed transition {TransitionCode} from {FromStatus} to "
                    + "{ToStatus} for reservation {ReservationId} tenant {TenantId} actor {ActorId} "
                    + "(correlation {CorrelationId}).",
                transition.ActionName,
                transition.TransitionCode,
                transition.FromStatus,
                transition.ToStatus,
                reservation.Id,
                tenantId,
                _currentUser.Id,
                correlationId
            );
        }

        return txResult;
    }

    /// <summary>
    /// Reverses the reservation's current leaf allocation. T14/T15 can move a confirmed
    /// reservation after its original HoldCreated entries were written, so historical hold ledger
    /// rows are evidence, not a safe pointer to the allocation that exists now. The authoritative
    /// current resource/interval/quantity lives on Reservation; the bucket grid is derived with
    /// the same D-24 helper that acquired it. The caller already owns lifecycle CAS, and every
    /// bucket CAS plus negative ledger append remains in the same transaction.
    /// </summary>
    protected async Task<Result> ReleaseCapacityAsync(
        Guid tenantId,
        Reservation reservation,
        CapacityLedgerEntryReason releaseReason,
        string actionName,
        Guid correlationId,
        CancellationToken ct
    )
    {
        var interval = new Core.Domain.Primitives.TimeInterval(
            DateTime.SpecifyKind(reservation.RequestedStartUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(reservation.RequestedEndUtc, DateTimeKind.Utc)
        );
        var allocationKeys = Venue.Domain.ConflictEngine.ConflictEvaluator.DeriveLockOrder(
            [reservation.ResourceId],
            interval
        );

        foreach (var key in allocationKeys)
        {
            var bucket = await _bucketRepository.GetExistingAsync(
                tenantId,
                key.ResourceId,
                key.BucketStartUtc,
                ct
            );

            if (bucket is null || bucket.ConsumedQuantity < reservation.Quantity)
            {
                _logger.LogError(
                    "Reservation {ActionName} capacity integrity failure for reservation {ReservationId} "
                        + "tenant {TenantId}, resource {ResourceId}, bucket {BucketStartUtc}: bucket present "
                        + "{BucketPresent}, consumed {ConsumedQuantity}, release {ReleaseQuantity} "
                        + "(correlation {CorrelationId}).",
                    actionName,
                    reservation.Id,
                    tenantId,
                    key.ResourceId,
                    key.BucketStartUtc,
                    bucket is not null,
                    bucket?.ConsumedQuantity,
                    reservation.Quantity,
                    correlationId
                );
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.capacityReleaseInconsistent"]
                );
            }

            var applied = await _bucketRepository.TryApplyDeltaAsync(
                tenantId,
                key.ResourceId,
                key.BucketStartUtc,
                bucket.ConsumedQuantity - reservation.Quantity,
                bucket.Version,
                ct
            );

            if (applied == 0)
            {
                _logger.LogWarning(
                    "Reservation {ActionName} capacity release lost bucket CAS for reservation "
                        + "{ReservationId} tenant {TenantId}, resource {ResourceId}, bucket {BucketStartUtc} "
                        + "(correlation {CorrelationId}).",
                    actionName,
                    reservation.Id,
                    tenantId,
                    key.ResourceId,
                    key.BucketStartUtc,
                    correlationId
                );
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l["booking.capacityReleaseBusy"]
                );
            }

            await _ledgerRepository.AddAsync(
                new CapacityLedgerEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceId = key.ResourceId,
                    ReservationId = reservation.Id,
                    BucketStartUtc = key.BucketStartUtc,
                    DeltaQuantity = -reservation.Quantity,
                    Reason = releaseReason,
                },
                ct
            );
        }

        return Result.Success();
    }
}
