using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Request validation, replay checks, and availability resolution helpers for <see cref="CreateHoldCommandHandler"/>.
/// </summary>
public sealed partial class CreateHoldCommandHandler
{
    private async Task<
        Result<(
            Guid TenantId,
            Reservation Reservation,
            SchedulableResource Resource,
            Result<CreateHoldResult>? ReplayResult
        )>
    > ResolveAuthorizedTargetAndCheckReplayAsync(CreateHoldCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // Verify hold creation permission directly from trusted server context.
        if (!_currentUser.HasPermission(CreatePermission))
        {
            _logger.LogWarning(
                "Booking hold denied: actor {ActorId} tenant {TenantId} lacks permission {Permission} (correlation {CorrelationId}).",
                _currentUser.Id,
                tenantId,
                CreatePermission,
                Guid.NewGuid()
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["booking.permissionDenied"]);
        }

        var idempotencyKeyResult = IdempotencyKey.Create(
            tenantId.Value,
            OperationName,
            request.IdempotencyKey
        );
        if (!idempotencyKeyResult.IsSuccess)
        {
            return idempotencyKeyResult.Error;
        }

        var reservationId = _idEncryption.TryDecrypt(request.ReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation == null || reservation.IsDeleted || reservation.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (resource == null || resource.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }

        var scopeResult = await _scope.EnsureCanAccessAsync(resource, ct);
        if (!scopeResult.IsSuccess)
        {
            return scopeResult.Error;
        }

        // A durable receipt cannot preserve authority after the reservation leaves this actor's
        // current operational scope. Resolve the owning target before returning any cached result.
        var existingRecord = await _idempotencyRepository.GetAsync(
            OperationName,
            request.IdempotencyKey,
            ct
        );
        if (existingRecord is not null)
        {
            var replay = BookingIdempotencyRecordMapper.Deserialize<CreateHoldResult>(
                existingRecord
            );
            if (replay.IsSuccess)
            {
                var replayReservationId = _idEncryption.TryDecrypt(replay.Value.ReservationId);
                if (
                    !replayReservationId.HasValue
                    || replayReservationId.Value != reservationId.Value
                )
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["booking.idempotencyKeyPayloadConflict"]
                    );
                }
            }

            return (
                tenantId.Value,
                reservation,
                resource,
                replay.IsSuccess ? replay.WithIdempotentReplay() : replay
            );
        }

        return (tenantId.Value, reservation, resource, null);
    }

    private async Task<
        Result<(AvailabilityProjection Availability, AllocationRequest AllocationRequest)>
    > ValidateSlotAndReserveQuotaAsync(
        Guid tenantId,
        Reservation reservation,
        SchedulableResource resource,
        string idempotencyKey,
        CancellationToken ct
    )
    {
        // T03 (from Requested) and T04 (walk-in fast path, from Draft) are the only valid sources —
        // VEN-05: read that from the lifecycle matrix rather than restating it, so this stays in
        // agreement with D-01 by construction. Check after receipt lookup so a successful request
        // can replay when its reservation is already Held; the transition CAS remains the write
        // linearization point for requests without a prior successful receipt.
        if (!reservation.CanTransitionTo(ReservationStatus.Held))
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.notEligibleForHold"]);
        }

        if (resource.IsComposite || resource.Capacity is null)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["booking.compositeNotBookable"]
            );
        }

        if (_slotPolicyValidator is not null)
        {
            var slotValidation = await _slotPolicyValidator.ValidateSlotAsync(
                resource,
                reservation.RequestedStartUtc,
                reservation.RequestedEndUtc,
                ct
            );
            if (!slotValidation.IsSuccess)
            {
                return slotValidation.Error;
            }
        }

        var interval = new TimeInterval(
            DateTime.SpecifyKind(reservation.RequestedStartUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(reservation.RequestedEndUtc, DateTimeKind.Utc)
        );
        var allocationRequest = new AllocationRequest(resource.Id, reservation.Quantity, interval);

        var availabilityResult = await _availabilityResolver.ResolveAsync(
            resource.Id,
            allocationRequest.EffectiveInterval,
            ct
        );
        if (!availabilityResult.IsSuccess)
        {
            return availabilityResult.Error;
        }

        var maxActiveHolds = await _featureChecker.GetLimitAsync(
            tenantId,
            "Venue.MaxActiveHolds",
            ct
        );
        if (maxActiveHolds >= 0)
        {
            var activeHoldsCount = await _bookingHoldRepository.CountActiveForTenantAsync(
                tenantId,
                ct
            );
            if (activeHoldsCount >= maxActiveHolds)
            {
                var holdQuotaError = Error.Validation(
                    ErrorCodes.QuotaExceeded,
                    _l["booking.maxActiveHoldsExceeded"]
                );
                await PersistIdempotencyOutcomeAsync(
                    tenantId,
                    idempotencyKey,
                    Result.Failure<CreateHoldResult>(holdQuotaError),
                    ct
                );
                return holdQuotaError;
            }
        }

        // Pre-reserve quota slot before acquiring capacity lock to avoid compensating capacity allocations on quota exhaustion.
        var quotaReserved = await _quotaCounterService.TryReserveSlotAsync(
            tenantId,
            QuotaResourceType,
            ct
        );
        if (!quotaReserved)
        {
            var quotaError = Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l["booking.quotaExceeded"]
            );
            await PersistIdempotencyOutcomeAsync(
                tenantId,
                idempotencyKey,
                Result.Failure<CreateHoldResult>(quotaError),
                ct
            );
            return quotaError;
        }

        return (availabilityResult.Value, allocationRequest);
    }
}
