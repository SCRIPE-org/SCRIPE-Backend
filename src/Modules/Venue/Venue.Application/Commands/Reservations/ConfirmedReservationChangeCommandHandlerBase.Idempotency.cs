using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Durable idempotency receipt fingerprinting and replay helpers for <see cref="ConfirmedReservationChangeCommandHandlerBase"/>.
/// </summary>
public abstract partial class ConfirmedReservationChangeCommandHandlerBase
{
    private static string CreateRequestFingerprint(
        Guid reservationId,
        Guid targetResourceId,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        Guid? priceQuoteId
    )
    {
        var canonical =
            $"change-v{IdempotencyFingerprintVersion}\n{reservationId:N}\n{targetResourceId:N}"
            + $"\n{targetStartUtc.Ticks}\n{targetEndUtc.Ticks}\n{priceQuoteId?.ToString("N") ?? "-"}";
        return Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))
            .ToLowerInvariant();
    }

    private Result<ReservationLifecycleActionResult> ReplayChange(
        BookingIdempotencyRecord record,
        Guid requestedReservationId,
        Guid requestedTargetResourceId,
        DateTime requestedStartUtc,
        DateTime requestedEndUtc,
        string requestFingerprint,
        Reservation currentReservation
    )
    {
        if (record.ValueTypeName == typeof(ChangeIdempotencyReceipt).FullName)
        {
            var receiptResult =
                BookingIdempotencyRecordMapper.Deserialize<ChangeIdempotencyReceipt>(record);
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

        // Older receipts did not persist their request payload. Their resulting allocation still
        // lets us reject a different reservation, target, or interval while keeping them readable.
        var replay = BookingIdempotencyRecordMapper.Deserialize<ReservationLifecycleActionResult>(
            record
        );
        if (replay.IsSuccess)
        {
            var replayReservationId = _ids.TryDecrypt(replay.Value.ReservationId);
            if (
                !replayReservationId.HasValue
                || replayReservationId.Value != requestedReservationId
                || currentReservation.ResourceId != requestedTargetResourceId
                || currentReservation.RequestedStartUtc != requestedStartUtc
                || currentReservation.RequestedEndUtc != requestedEndUtc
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

    private sealed record ChangeIdempotencyReceipt(
        int FingerprintVersion,
        string RequestFingerprint,
        ReservationLifecycleActionResult Result
    );

    private static string CreateCommercialCaptureKey(string operationName, string idempotencyKey) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes($"{operationName}:{idempotencyKey}"))
        );

    private async Task MarkPriceSnapshotBoundAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        Guid reservationId,
        CancellationToken ct
    )
    {
        if (_priceSnapshots is null)
            return;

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
                    "Reservation commercial change committed for reservation {ReservationId} tenant {TenantId}, but snapshot {PriceSnapshotId} could not be marked bound. Code={ErrorCode}; reconciliation required.",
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
                "Reservation commercial change committed for reservation {ReservationId} tenant {TenantId}, but snapshot {PriceSnapshotId} could not be marked bound; reconciliation required.",
                reservationId,
                tenantId,
                priceSnapshotId
            );
        }
    }
}
