using Core.Application.Common;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Atomic draft persistence and durable idempotency replay helpers for <see cref="CreateBookingDraftCommandHandler"/>.
/// </summary>
public sealed partial class CreateBookingDraftCommandHandler
{
    private async Task<Result<string>> CommitDraftWithOptionalIdempotencyAsync(
        Guid tenantId,
        Guid resourceId,
        Guid customerContactId,
        Guid bookerContactId,
        Guid payerContactId,
        DateTime startUtc,
        DateTime endUtc,
        int quantity,
        string? idempotencyKey,
        string requestFingerprint,
        CancellationToken ct
    )
    {
        var reservationNumber = await GenerateUniqueReservationNumberAsync(ct);

        var reservation = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationNumber = reservationNumber,
            // Status is not set here: T01 is the creation of the state, not a transition into it,
            // and Reservation defaults to Draft. Restating it would need a public setter, which is
            // exactly what VEN-05 removes — the T01 history row below still records the arrival.
            ResourceId = resourceId,
            RequestedStartUtc = startUtc,
            RequestedEndUtc = endUtc,
            Quantity = quantity,
            CustomerContactId = customerContactId,
            BookerContactId = bookerContactId,
            PayerContactId = payerContactId,
        };

        await _reservationRepository.AddAsync(reservation, ct);

        await _historyRepository.AddAsync(
            new BookingStatusHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ReservationId = reservation.Id,
                FromStatus = null,
                ToStatus = ReservationStatus.Draft,
                TransitionCode = "T01",
                ActorId = _currentUser.Id,
                ActorType = "Staff",
                CorrelationId = Guid.NewGuid(),
            },
            ct
        );

        var encryptedReservationId = _idEncryption.Encrypt(reservation.Id);

        if (idempotencyKey is null)
        {
            await _unitOfWork.SaveChangesAsync(ct);
            return encryptedReservationId;
        }

        var receipt = new BookingDraftIdempotencyReceipt(
            1,
            requestFingerprint,
            encryptedReservationId
        );
        await _idempotencyRepository.AddAsync(
            BookingIdempotencyRecordMapper.ToRecord(
                tenantId,
                IdempotencyOperationName,
                idempotencyKey,
                Result.Success(receipt)
            ),
            ct
        );

        try
        {
            // Reservation, T01 history, and the unique receipt are committed by the same
            // SaveChanges transaction. A key race rolls back all three before replay lookup.
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Keep Application provider-agnostic: only treat a failed write as a replay when
            // a committed same-key receipt is observable after clearing the failed unit of work.
            _unitOfWork.ClearTrackingAfterFailedSave();
            var winningReceipt = await _idempotencyRepository.GetAsync(
                IdempotencyOperationName,
                idempotencyKey,
                ct
            );
            if (winningReceipt is null)
            {
                throw;
            }

            return ReplayDraft(winningReceipt, requestFingerprint);
        }

        return encryptedReservationId;
    }

    private async Task<string> GenerateUniqueReservationNumberAsync(CancellationToken ct)
    {
        const int maxAttempts = 5;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            var candidate = $"RES-{DateTime.UtcNow:yyyyMMdd}-{RandomSuffix(6)}";
            if (!await _reservationRepository.ReservationNumberExistsAsync(candidate, ct))
            {
                return candidate;
            }
        }

        // Astronomically unlikely (6 chars from a 32-symbol alphabet = 1B+ combinations per day)
        // to exhaust 5 attempts; fall back to a value that is unique by construction.
        return $"RES-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..26];
    }

    private static string RandomSuffix(int length)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I ambiguity
        Span<char> buffer = stackalloc char[length];
        for (var i = 0; i < length; i++)
        {
            buffer[i] = alphabet[Random.Shared.Next(alphabet.Length)];
        }

        return new string(buffer);
    }
}
