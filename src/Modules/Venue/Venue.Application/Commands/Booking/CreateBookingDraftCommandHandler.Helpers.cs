using System.Security.Cryptography;
using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Slot-policy validation and idempotency payload helpers for <see cref="CreateBookingDraftCommandHandler"/>.
/// </summary>
public sealed partial class CreateBookingDraftCommandHandler
{
    private async Task<Result> ValidateSlotAndAdvancePolicyAsync(
        Guid tenantId,
        SchedulableResource resource,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct
    )
    {
        if (_slotPolicyValidator is not null)
        {
            var slotValidation = await _slotPolicyValidator.ValidateSlotAsync(
                resource,
                startUtc,
                endUtc,
                ct
            );
            if (!slotValidation.IsSuccess)
            {
                return slotValidation.Error;
            }
        }

        var maxAdvanceDays = await _featureChecker.GetLimitAsync(
            tenantId,
            "Venue.MaxBookingDaysInAdvance",
            ct
        );
        if (maxAdvanceDays > 0)
        {
            var daysInAdvance = (startUtc.Date - DateTime.UtcNow.Date).TotalDays;
            if (daysInAdvance > maxAdvanceDays)
            {
                return Error.Validation(
                    ErrorCodes.QuotaExceeded,
                    _l["booking.maxAdvanceDaysExceeded", new { maxDays = maxAdvanceDays }]
                );
            }
        }

        return Result.Success();
    }

    private Result<string> ReplayDraft(BookingIdempotencyRecord record, string requestFingerprint)
    {
        var receiptResult =
            BookingIdempotencyRecordMapper.Deserialize<BookingDraftIdempotencyReceipt>(record);
        if (!receiptResult.IsSuccess)
        {
            return Result.Failure<string>(receiptResult.Error);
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

        return Result.Replay(receipt.EncryptedReservationId);
    }

    private static bool FingerprintsMatch(
        int version,
        string storedFingerprint,
        string requestFingerprint
    )
    {
        if (version != 1 || storedFingerprint.Length != 64 || requestFingerprint.Length != 64)
        {
            return false;
        }

        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(storedFingerprint),
                Convert.FromHexString(requestFingerprint)
            );
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string CreateRequestFingerprint(
        Guid resourceId,
        Guid customerPartyId,
        Guid bookerPartyId,
        Guid payerPartyId,
        DateTime startUtc,
        DateTime endUtc,
        int quantity
    )
    {
        var canonicalRequest = new DraftRequestFingerprintV1(
            1,
            resourceId,
            customerPartyId,
            bookerPartyId,
            payerPartyId,
            startUtc.Ticks,
            endUtc.Ticks,
            quantity
        );
        return Convert.ToHexString(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonicalRequest))
        );
    }

    private sealed record DraftRequestFingerprintV1(
        int Version,
        Guid ResourceId,
        Guid CustomerPartyId,
        Guid BookerPartyId,
        Guid PayerPartyId,
        long RequestedStartUtcTicks,
        long RequestedEndUtcTicks,
        int Quantity
    );

    /// <summary>Decrypts and validates a party id fail-closed via IContactReader (D-25) — a foreign or missing party id returns the identical NotFound as a malformed one, enumeration-safe.</summary>
    private async Task<Result<Guid>> ResolvePartyAsync(
        Guid tenantId,
        string encryptedPartyId,
        CancellationToken ct
    )
    {
        var partyId = _idEncryption.TryDecrypt(encryptedPartyId);
        if (!partyId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("party") }]
            );
        }

        var partyResult = await _partyReader.GetByIdAsync(tenantId, partyId.Value, ct);
        if (!partyResult.IsSuccess)
        {
            return Result.Failure<Guid>(partyResult.Error);
        }

        return Result.Success(partyResult.Value.ContactId);
    }
}
