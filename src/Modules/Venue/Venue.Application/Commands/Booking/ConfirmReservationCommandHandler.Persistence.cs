using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Transactional hold-conversion and price snapshot binding helpers for <see cref="ConfirmReservationCommandHandler"/>.
/// </summary>
public sealed partial class ConfirmReservationCommandHandler
{
    private async Task<Result<ConfirmReservationResult>> ExecuteConfirmationTransactionAsync(
        Guid tenantId,
        Reservation reservation,
        SchedulableResource resource,
        BookingHold hold,
        Guid priceQuoteId,
        string idempotencyKey,
        string requestFingerprint,
        CancellationToken ct
    )
    {
        Guid? committedPriceSnapshotId = null;
        var lostHoldRace = false;

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<
            Result<ConfirmReservationResult>
        >(
            async token =>
            {
                committedPriceSnapshotId = null;
                lostHoldRace = false;

                // D-24 linearization point. Deliberately before the reservation transition: whichever
                // caller wins this owns the confirmation, and a loser has nothing to unwind. The
                // persisted expiry predicate is part of the same UPDATE, so an active row at or before
                // its expiry boundary cannot be converted merely because the sweep has not run yet.
                var converted = await _bookingHoldRepository.TryConvertAsync(
                    tenantId,
                    hold.Id,
                    _clock.UtcNow,
                    token
                );
                if (converted == 0)
                {
                    // Lost to a concurrent confirm, or the expiry job took the hold first. Not cached
                    // against the idempotency key — a replay should re-observe live state rather than be
                    // bound permanently to this failure.
                    lostHoldRace = true;
                    return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.noActiveHold"]);
                }

                var snapshot = await _priceSnapshots.CapturePendingAsync(
                    new PriceSnapshotCaptureRequest(
                        tenantId,
                        priceQuoteId,
                        reservation.Id,
                        reservation.ResourceId,
                        reservation.PayerPartyId,
                        reservation.Quantity,
                        reservation.RequestedStartUtc,
                        reservation.RequestedEndUtc,
                        idempotencyKey,
                        _currentUser.Id
                    ),
                    token
                );
                if (!snapshot.IsSuccess)
                {
                    return Result.Failure<ConfirmReservationResult>(snapshot.Error);
                }

                var priceSnapshotId = snapshot.Value.PriceSnapshotId;
                var snapshotBound = await _reservationRepository.TryBindPriceSnapshotAsync(
                    reservation.Id,
                    priceSnapshotId,
                    token
                );
                if (snapshotBound == 0)
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["booking.notEligibleForConfirmation"]
                    );
                }

                // ExecuteUpdate does not update the tracked reservation used below for audit/result.
                reservation.PriceSnapshotId = priceSnapshotId;

                var transitioned = await _reservationRepository.TryTransitionStatusAsync(
                    reservation.Id,
                    ReservationStatus.Held,
                    ReservationStatus.Confirmed,
                    token
                );
                if (transitioned == 0)
                {
                    // Unreachable while the hold CAS above is the only route to Confirmed, but kept for
                    // the same reason CreateHoldCommandHandler keeps its equivalent: a future command
                    // that moves a reservation off Held must not have its transition silently overwritten.
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["booking.notEligibleForConfirmation"]
                    );
                }

                // ExecuteUpdate does not feed the change tracker; bring the tracked instance back in line
                // through the domain guard rather than by assignment (VEN-05).
                reservation.TransitionTo(ReservationStatus.Confirmed);

                // The outbox event is attached to the tracked reservation and therefore persists in the
                // same RSB transaction as T06/history/idempotency. Finance consumes it asynchronously;
                // no Finance persistence or distributed transaction crosses this boundary.
                reservation.RecordCommercialSnapshotBound(resource.FacilityResourceProfileId);

                // Zero delta on purpose: confirmation transfers an allocation rather than changing one.
                // Recorded so the ledger can explain why this hold went inactive without a release.
                await _ledgerRepository.AddAsync(
                    new CapacityLedgerEntry
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ResourceId = reservation.ResourceId,
                        ReservationId = reservation.Id,
                        BookingHoldId = hold.Id,
                        BucketStartUtc = reservation.RequestedStartUtc,
                        DeltaQuantity = 0,
                        Reason = CapacityLedgerEntryReason.HoldConverted,
                    },
                    token
                );

                await _historyRepository.AddAsync(
                    new BookingStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ReservationId = reservation.Id,
                        FromStatus = ReservationStatus.Held,
                        ToStatus = ReservationStatus.Confirmed,
                        TransitionCode = "T06",
                        ActorId = _currentUser.Id,
                        ActorType = "Staff",
                        CorrelationId = Guid.NewGuid(),
                    },
                    token
                );

                var successResult = Result.Success(
                    new ConfirmReservationResult(
                        _idEncryption.Encrypt(reservation.Id),
                        _idEncryption.Encrypt(hold.Id)
                    )
                );

                var receipt = new ConfirmReservationIdempotencyReceipt(
                    IdempotencyFingerprintVersion,
                    requestFingerprint,
                    successResult.Value
                );
                await _idempotencyRepository.AddAsync(
                    BookingIdempotencyRecordMapper.ToRecord(
                        tenantId,
                        OperationName,
                        idempotencyKey,
                        Result.Success(receipt)
                    ),
                    token
                );

                committedPriceSnapshotId = priceSnapshotId;
                return successResult;
            },
            ct
        );

        if (lostHoldRace)
        {
            var winner = await _idempotencyRepository.GetAsync(OperationName, idempotencyKey, ct);
            if (winner is not null)
            {
                return ReplayConfirm(winner, reservation.Id, requestFingerprint);
            }

            return txResult;
        }

        if (txResult.IsSuccess && committedPriceSnapshotId.HasValue)
        {
            await MarkPriceSnapshotBoundAsync(
                tenantId,
                committedPriceSnapshotId.Value,
                reservation.Id,
                ct
            );

            // After the commit, and outside it. See the class doc: a quota confirm has no inverse, so
            // it must not run before a transaction that might still roll back.
            await ConfirmQuotaSlotAsync(tenantId, reservation.Id, ct);
        }

        return txResult;
    }

    /// <summary>
    /// Moves the tenant's quota slot from held to consumed. Failures are logged, never rethrown: by
    /// the time this runs the booking is durably committed and the caller has been told it is
    /// confirmed. Undoing that over a counter discrepancy would be the worse outcome — the counter is
    /// repairable by reconciliation, a retracted confirmation is not.
    /// </summary>
    private async Task ConfirmQuotaSlotAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct
    )
    {
        try
        {
            await _quotaCounterService.ConfirmReservationAsync(tenantId, QuotaResourceType, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Reservation {ReservationId} was confirmed and committed for tenant {TenantId}, but the quota "
                    + "confirmation ({ResourceType}) failed. The counter now holds a stale reserved slot and understates "
                    + "usage by one; RECONCILIATION REQUIRED. The booking itself is valid and must not be reversed.",
                reservationId,
                tenantId,
                QuotaResourceType
            );
        }
    }

    private async Task MarkPriceSnapshotBoundAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        Guid reservationId,
        CancellationToken ct
    )
    {
        try
        {
            var result = await _priceSnapshots.MarkBoundAsync(
                tenantId,
                priceSnapshotId,
                reservationId,
                _currentUser.Id,
                ct
            );
            if (!result.IsSuccess)
            {
                _logger.LogError(
                    "Reservation {ReservationId} committed for tenant {TenantId}, but price snapshot {PriceSnapshotId} "
                        + "could not be marked bound. Code={ErrorCode}; reconciliation required.",
                    reservationId,
                    tenantId,
                    priceSnapshotId,
                    result.Error.Code
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Reservation {ReservationId} committed for tenant {TenantId}, but price snapshot {PriceSnapshotId} "
                    + "could not be marked bound; reconciliation required.",
                reservationId,
                tenantId,
                priceSnapshotId
            );
        }
    }
}
