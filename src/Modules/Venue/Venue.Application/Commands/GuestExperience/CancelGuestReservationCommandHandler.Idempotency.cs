using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Durable idempotency receipt fingerprinting and replay helpers for <see cref="CancelGuestReservationCommandHandler"/>.
/// </summary>
public sealed partial class CancelGuestReservationCommandHandler
{
    private async Task<Result<CancelGuestReservationResponse>?> TryReplayAsync(
        string? idempotencyKey,
        string reservationNumber,
        string requestFingerprint,
        CancellationToken ct
    )
    {
        // Current guest access is checked before replay, then the ambient tenant filter scopes the
        // receipt lookup. Bind the replayed response to this reservation so a key reused for a
        // different reservation cannot disclose its reservation number or status. Compare the
        // effective request fingerprint as well so a reused key cannot hide a changed audit reason.
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return null;
        }

        var existingRecord = await _idempotencyRepository.GetAsync(
            OperationName,
            idempotencyKey,
            ct
        );
        if (existingRecord is null)
        {
            return null;
        }

        var receipt = DeserializeGuestCancellationReceipt(existingRecord);
        if (
            receipt is null
            || receipt.Response is null
            || receipt.Response.ReservationNumber != reservationNumber
            || !string.Equals(
                receipt.RequestFingerprint,
                requestFingerprint,
                StringComparison.Ordinal
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.changeOperationConcurrent"]
            );
        }

        return Result.Replay(receipt.Response);
    }

    private static string NormalizeCancellationReason(string? reason) =>
        string.IsNullOrWhiteSpace(reason)
            ? "Cancellation initiated by customer via secure link."
            : reason.Trim();

    private static string ComputeCancellationFingerprint(
        Guid tenantId,
        Guid reservationId,
        string reason
    )
    {
        var canonicalPayload = JsonSerializer.Serialize(
            new
            {
                Version = 1,
                TenantId = tenantId,
                ReservationId = reservationId,
                Reason = reason,
            }
        );

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalPayload)));
    }

    private static BookingIdempotencyRecord CreateGuestCancellationReceipt(
        Guid tenantId,
        string key,
        CancelGuestReservationResponse response,
        string requestFingerprint
    )
    {
        var receipt = new GuestCancellationReceiptV1(requestFingerprint, response);
        return new BookingIdempotencyRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OperationName = OperationName,
            Key = key,
            IsSuccess = true,
            ValueJson = JsonSerializer.Serialize(receipt),
            ValueTypeName = ReceiptValueTypeName,
        };
    }

    private static GuestCancellationReceiptV1? DeserializeGuestCancellationReceipt(
        BookingIdempotencyRecord record
    )
    {
        if (
            !record.IsSuccess
            || record.ValueTypeName != ReceiptValueTypeName
            || string.IsNullOrWhiteSpace(record.ValueJson)
        )
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<GuestCancellationReceiptV1>(record.ValueJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record GuestCancellationReceiptV1(
        string RequestFingerprint,
        CancelGuestReservationResponse Response
    );
}
