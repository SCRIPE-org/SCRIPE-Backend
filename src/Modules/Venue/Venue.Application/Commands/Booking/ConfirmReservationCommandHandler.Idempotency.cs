using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Idempotency fingerprinting and replay resolution helpers for <see cref="ConfirmReservationCommandHandler"/>.
/// </summary>
public sealed partial class ConfirmReservationCommandHandler
{
    private static string CreateRequestFingerprint(Guid reservationId, Guid priceQuoteId)
    {
        var canonical =
            $"confirm-v{IdempotencyFingerprintVersion}\n{reservationId:N}\n{priceQuoteId:N}";
        return Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))
            .ToLowerInvariant();
    }

    private static bool FingerprintsMatch(int version, string stored, string current) =>
        version == IdempotencyFingerprintVersion
        && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(stored),
            Encoding.ASCII.GetBytes(current)
        );

    private Result<ConfirmReservationResult> ReplayConfirm(
        BookingIdempotencyRecord record,
        Guid requestedReservationId,
        string requestFingerprint
    )
    {
        if (record.ValueTypeName == typeof(ConfirmReservationIdempotencyReceipt).FullName)
        {
            var receiptResult =
                BookingIdempotencyRecordMapper.Deserialize<ConfirmReservationIdempotencyReceipt>(
                    record
                );
            if (!receiptResult.IsSuccess)
            {
                return Result.Failure<ConfirmReservationResult>(receiptResult.Error);
            }

            var receipt = receiptResult.Value;
            if (
                !FingerprintsMatch(
                    receipt.FingerprintVersion,
                    receipt.RequestFingerprint,
                    requestFingerprint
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

        // Backward compatibility for durable receipts written before fingerprint version 1.
        // Their original quote ID was not stored, so legacy replay can verify only the target.
        var replay = BookingIdempotencyRecordMapper.Deserialize<ConfirmReservationResult>(record);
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

    private sealed record ConfirmReservationIdempotencyReceipt(
        int FingerprintVersion,
        string RequestFingerprint,
        ConfirmReservationResult Result
    );
}
