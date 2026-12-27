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
        Guid customerContactId,
        Guid bookerContactId,
        Guid payerContactId,
        DateTime startUtc,
        DateTime endUtc,
        int quantity
    )
    {
        var canonicalRequest = new DraftRequestFingerprintV1(
            1,
            resourceId,
            customerContactId,
            bookerContactId,
            payerContactId,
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
        Guid CustomerContactId,
        Guid BookerContactId,
        Guid PayerContactId,
        long RequestedStartUtcTicks,
        long RequestedEndUtcTicks,
        int Quantity
    );

    /// <summary>Decrypts and validates a contact id fail-closed via IContactReader (D-25) — a foreign or missing contact id returns the identical NotFound as a malformed one, enumeration-safe.</summary>
    private async Task<Result<Guid>> ResolveContactAsync(
        Guid tenantId,
        string encryptedContactId,
        CancellationToken ct
    )
    {
        var contactId = _idEncryption.TryDecrypt(encryptedContactId);
        if (!contactId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("contact") }]
            );
        }

        var contactResult = await _contactReader.GetByIdAsync(tenantId, contactId.Value, ct);
        if (!contactResult.IsSuccess)
        {
            return Result.Failure<Guid>(contactResult.Error);
        }

        return Result.Success(contactResult.Value.ContactId);
    }
}
