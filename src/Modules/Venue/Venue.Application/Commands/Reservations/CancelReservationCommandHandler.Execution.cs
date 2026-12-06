using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Atomic cancellation transaction, capacity release, and replay helpers for <see cref="CancelReservationCommandHandler"/>.
/// </summary>
public sealed partial class CancelReservationCommandHandler
{
    private async Task<
        Result<ReservationLifecycleActionResult>
    > ExecuteCancellationTransactionAsync(
        Guid tenantId,
        Reservation reservation,
        ReservationStatus source,
        BookingHold? activeHold,
        string reason,
        string idempotencyKey,
        string requestFingerprint,
        CancellationToken ct
    )
    {
        var correlationId = Guid.NewGuid();
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<
            Result<ReservationLifecycleActionResult>
        >(
            async token =>
            {
                if (
                    activeHold is not null
                    && await _holds.TryReleaseAsync(tenantId, activeHold.Id, token) == 0
                )
                {
                    return Error.Conflict(
                        ErrorCodes.ConcurrencyConflict,
                        _l["booking.changeOperationConcurrent"]
                    );
                }

                if (
                    await _reservationRepository.TryTransitionStatusAsync(
                        reservation.Id,
                        source,
                        ReservationStatus.Cancelled,
                        token
                    ) == 0
                )
                {
                    return Error.Conflict(
                        ErrorCodes.ConcurrencyConflict,
                        _l["booking.changeOperationConcurrent"]
                    );
                }

                reservation.TransitionTo(ReservationStatus.Cancelled);
                if (source is ReservationStatus.Held or ReservationStatus.Confirmed)
                {
                    var release = await ReleaseCapacityAsync(
                        tenantId,
                        reservation,
                        CapacityLedgerEntryReason.ReservationCancelled,
                        "Cancel",
                        correlationId,
                        token
                    );
                    if (!release.IsSuccess)
                    {
                        return Result.Failure<ReservationLifecycleActionResult>(release.Error);
                    }
                }

                await _historyRepository.AddAsync(
                    new BookingStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ReservationId = reservation.Id,
                        FromStatus = source,
                        ToStatus = ReservationStatus.Cancelled,
                        TransitionCode = "T13",
                        ActorId = _currentUser.Id,
                        ActorType = "Staff",
                        Reason = reason,
                        CorrelationId = correlationId,
                    },
                    token
                );

                var result = new ReservationLifecycleActionResult(
                    _idEncryption.Encrypt(reservation.Id),
                    ReservationStatus.Cancelled.ToString()
                );
                var receipt = new CancellationIdempotencyReceipt(
                    IdempotencyFingerprintVersion,
                    requestFingerprint,
                    result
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

                return Result.Success(result);
            },
            ct
        );

        if (txResult.IsSuccess)
        {
            if (activeHold is not null)
            {
                try
                {
                    await _quota.ReleaseReservationAsync(
                        tenantId,
                        QuotaResourceTypes.Reservation,
                        ct
                    );
                }
                catch (Exception ex)
                {
                    _typedLogger.LogError(
                        ex,
                        "Reservation {ReservationId} cancellation released its hold in RSB but quota release failed for tenant {TenantId}; reconciliation required.",
                        reservation.Id,
                        tenantId
                    );
                }
            }

            _typedLogger.LogInformation(
                "Reservation cancellation committed T13 for reservation {ReservationId} tenant {TenantId} actor {ActorId} correlation {CorrelationId}.",
                reservation.Id,
                tenantId,
                _currentUser.Id,
                correlationId
            );
        }

        return txResult;
    }

    private Result<ReservationLifecycleActionResult> ReplayCancellation(
        BookingIdempotencyRecord existing,
        Guid requestedReservationId,
        string requestFingerprint
    )
    {
        if (existing.ValueTypeName == typeof(CancellationIdempotencyReceipt).FullName)
        {
            var receiptResult =
                BookingIdempotencyRecordMapper.Deserialize<CancellationIdempotencyReceipt>(
                    existing
                );
            if (!receiptResult.IsSuccess)
                return Result.Failure<ReservationLifecycleActionResult>(receiptResult.Error);

            var receipt = receiptResult.Value;
            if (
                receipt.FingerprintVersion != IdempotencyFingerprintVersion
                || !CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(receipt.RequestFingerprint),
                    Encoding.ASCII.GetBytes(requestFingerprint)
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.idempotencyKeyPayloadConflict"]
                );
            }

            return Result.Replay(receipt.Result);
        }

        // Older receipts did not include the request reason. Preserve their established
        // reservation-identity compatibility; new receipts bind the reason below.
        var replay = BookingIdempotencyRecordMapper.Deserialize<ReservationLifecycleActionResult>(
            existing
        );
        if (replay.IsSuccess)
        {
            var replayReservationId = _idEncryption.TryDecrypt(replay.Value.ReservationId);
            if (
                !replayReservationId.HasValue
                || replayReservationId.Value != requestedReservationId
            )
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.idempotencyKeyPayloadConflict"]
                );
        }

        return replay.IsSuccess ? replay.WithIdempotentReplay() : replay;
    }

    private static string CreateCancellationFingerprint(
        Guid reservationId,
        string? normalizedReason
    )
    {
        var reasonPart = normalizedReason is null
            ? "null"
            : $"{normalizedReason.Length}:{normalizedReason}";
        var canonical = $"cancel-v{IdempotencyFingerprintVersion}\n{reservationId:N}\n{reasonPart}";
        return Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))
            .ToLowerInvariant();
    }

    private sealed record CancellationIdempotencyReceipt(
        int FingerprintVersion,
        string RequestFingerprint,
        ReservationLifecycleActionResult Result
    );
}
