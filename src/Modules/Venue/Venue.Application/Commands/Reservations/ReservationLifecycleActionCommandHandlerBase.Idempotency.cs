using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Idempotency fingerprinting and replay helpers for <see cref="ReservationLifecycleActionCommandHandlerBase"/>.
/// </summary>
public abstract partial class ReservationLifecycleActionCommandHandlerBase
{
    private Result<ReservationLifecycleActionResult> ReplayLifecycleAction(
        BookingIdempotencyRecord record,
        Guid requestedReservationId,
        string requestFingerprint
    )
    {
        if (record.ValueTypeName == typeof(LifecycleActionIdempotencyReceipt).FullName)
        {
            var receiptResult =
                BookingIdempotencyRecordMapper.Deserialize<LifecycleActionIdempotencyReceipt>(
                    record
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

        // Legacy receipts stored only the result. Preserve their reservation identity check; the
        // original optional/reason payload cannot be reconstructed safely.
        var replay = BookingIdempotencyRecordMapper.Deserialize<ReservationLifecycleActionResult>(
            record
        );
        if (replay.IsSuccess)
        {
            var replayReservationId = _idEncryption.TryDecrypt(replay.Value.ReservationId);
            if (
                !replayReservationId.HasValue
                || replayReservationId.Value != requestedReservationId
            )
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.idempotencyKeyPayloadConflict"]
                );
            }
        }

        return replay.IsSuccess ? replay.WithIdempotentReplay() : replay;
    }

    private static string CreateRequestFingerprint(
        string operationName,
        Guid reservationId,
        string? normalizedReason
    )
    {
        var reasonPart = normalizedReason is null
            ? "null"
            : $"{normalizedReason.Length}:{normalizedReason}";
        var canonical =
            $"lifecycle-v{IdempotencyFingerprintVersion}\n{operationName}\n{reservationId:N}\n{reasonPart}";
        return Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))
            .ToLowerInvariant();
    }

    private sealed record LifecycleActionIdempotencyReceipt(
        int FingerprintVersion,
        string RequestFingerprint,
        ReservationLifecycleActionResult Result
    );
}
