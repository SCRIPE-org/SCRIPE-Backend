using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Capacity bucket allocation transaction execution helpers for <see cref="CreateHoldCommandHandler"/>.
/// </summary>
public sealed partial class CreateHoldCommandHandler
{
    private async Task<Result<CreateHoldResult>> ExecuteAllocationTransactionAsync(
        Guid tenantId,
        Reservation reservation,
        SchedulableResource resource,
        AvailabilityProjection availability,
        AllocationRequest allocationRequest,
        string idempotencyKey,
        CancellationToken ct
    )
    {
        var graph = ResourceGraph.ForLeaf(resource.Id);
        var policies = new[] { resource.Capacity! };
        Error? rejectedConflictError = null;

        try
        {
            var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<CreateHoldResult>>(
                async token =>
                {
                    rejectedConflictError = null;

                    var allocationResult = await _capacityAllocator.TryAllocateAsync(
                        tenantId,
                        graph,
                        policies,
                        availability,
                        allocationRequest,
                        token
                    );

                    if (!allocationResult.IsSuccess)
                    {
                        return Result.Failure<CreateHoldResult>(allocationResult.Error);
                    }

                    var outcome = allocationResult.Value;
                    if (!outcome.Evaluation.IsAllowed)
                    {
                        rejectedConflictError = ConflictRejectionMapper.ToError(
                            outcome.Evaluation,
                            _l
                        );
                        return rejectedConflictError;
                    }

                    // Atomically record hold, capacity ledger entries, status transition history, and commit transaction.
                    return await CommitHoldAllocationAsync(
                        tenantId,
                        reservation,
                        outcome,
                        idempotencyKey,
                        token
                    );
                },
                ct
            );

            if (!txResult.IsSuccess)
            {
                await _quotaCounterService.ReleaseReservationAsync(tenantId, QuotaResourceType, ct);
                if (rejectedConflictError is not null)
                {
                    await PersistIdempotencyOutcomeAsync(
                        tenantId,
                        idempotencyKey,
                        Result.Failure<CreateHoldResult>(rejectedConflictError),
                        ct
                    );
                }
            }

            return txResult;
        }
        catch
        {
            await _quotaCounterService.ReleaseReservationAsync(tenantId, QuotaResourceType, ct);
            throw;
        }
    }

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
                CorrelationId = Guid.NewGuid(),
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

        return successResult;
    }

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
