using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Venue.Application.Abstractions;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Represents the CreateHoldCommandHandler type.
/// </summary>
public sealed partial class CreateHoldCommandHandler
{
    /// <summary>
    /// Persists the active booking hold, associated capacity ledger entries, status transition history,
    /// and idempotency records within the active database transaction, and commits the transaction atomically.
    /// </summary>
    /// <remarks>
    /// When capacity and quota are secured, this method records the state transition (from Draft or Requested to Held),
    /// generates the ledger entries detailing resource reservation across affected time buckets, links any existing
    /// booking request, and writes the idempotency snapshot to guarantee safe replay semantics.
    /// </remarks>
    /// <param name="tenantId">The active tenant identifier.</param>
    /// <param name="reservation">The reservation entity being transitioned into held status.</param>
    /// <param name="outcome">The confirmed capacity allocation outcome containing the touched time buckets.</param>
    /// <param name="idempotencyKey">The client-provided idempotency key for this request.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A successful result containing the encrypted identifiers and hold expiration timestamp.</returns>
    private async Task<Result<CreateHoldResult>> CommitHoldAllocationAsync(
        Guid tenantId,
        Reservation reservation,
        CapacityAllocationOutcome outcome,
        string idempotencyKey,
        CancellationToken ct
    )
    {
        var fromStatus = reservation.Status;
        var transitionCode = fromStatus == ReservationStatus.Requested ? "T03" : "T04";

        var transitioned = await _reservationRepository.TryTransitionStatusAsync(
            reservation.Id,
            fromStatus,
            ReservationStatus.Held,
            ct
        );

        if (transitioned == 0)
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            await _quotaCounterService.ReleaseReservationAsync(tenantId, QuotaResourceType, ct);
            return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.notEligibleForHold"]);
        }

        reservation.TransitionTo(ReservationStatus.Held);

        BookingRequest? bookingRequest =
            fromStatus == ReservationStatus.Requested
                ? await _bookingRequestRepository.GetByReservationIdAsync(reservation.Id, ct)
                : null;

        var expiresAtUtc = DateTime.UtcNow.Add(HoldDuration);
        var hold = new BookingHold
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationId = reservation.Id,
            BookingRequestId = bookingRequest?.Id,
            IdempotencyKey = idempotencyKey,
            Status = BookingHoldStatus.Active,
            ExpiresAtUtc = expiresAtUtc,
        };
        await _bookingHoldRepository.AddAsync(hold, ct);

        foreach (var bucketKey in outcome.TouchedBuckets)
        {
            await _ledgerRepository.AddAsync(
                new CapacityLedgerEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceId = bucketKey.ResourceId,
                    ReservationId = reservation.Id,
                    BookingHoldId = hold.Id,
                    BucketStartUtc = bucketKey.BucketStartUtc,
                    DeltaQuantity = reservation.Quantity,
                    Reason = CapacityLedgerEntryReason.HoldCreated,
                },
                ct
            );
        }

        var correlationId = Guid.NewGuid();
        await _historyRepository.AddAsync(
            new BookingStatusHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ReservationId = reservation.Id,
                FromStatus = fromStatus,
                ToStatus = ReservationStatus.Held,
                TransitionCode = transitionCode,
                ActorId = _currentUser.Id,
                ActorType = "Staff",
                CorrelationId = correlationId,
            },
            ct
        );

        var result = new CreateHoldResult(
            _idEncryption.Encrypt(reservation.Id),
            _idEncryption.Encrypt(hold.Id),
            expiresAtUtc
        );
        var successResult = Result.Success(result);

        await _idempotencyRepository.AddAsync(
            BookingIdempotencyRecordMapper.ToRecord(
                tenantId,
                OperationName,
                idempotencyKey,
                successResult
            ),
            ct
        );

        // CommitTransactionAsync flushes tracked changes and commits atomically with the CAS bucket updates.
        await _unitOfWork.CommitTransactionAsync(ct);

        return successResult;
    }

    /// <summary>
    /// Persists an idempotency record for a rejected or failed hold operation to guarantee idempotent replays.
    /// </summary>
    /// <param name="tenantId">The active tenant identifier.</param>
    /// <param name="key">The idempotency key for the request.</param>
    /// <param name="result">The failure outcome to record.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    private async Task PersistIdempotencyOutcomeAsync(
        Guid tenantId,
        string key,
        Result<CreateHoldResult> result,
        CancellationToken ct
    )
    {
        await _idempotencyRepository.AddAsync(
            BookingIdempotencyRecordMapper.ToRecord(tenantId, OperationName, key, result),
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
