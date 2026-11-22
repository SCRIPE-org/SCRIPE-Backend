using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;
using Venue.Application.DTOs;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Transactional capacity release and booking hold cancellation helpers for <see cref="CancelGuestReservationCommandHandler"/>.
/// </summary>
public sealed partial class CancelGuestReservationCommandHandler
{
    private async Task<Result<CancelGuestReservationResponse>> ExecuteCancellationTransactionAsync(
        GuestSessionData session,
        GuestReservationAccess access,
        Reservation reservation,
        ReservationStatus source,
        BookingHold? activeHold,
        string reason,
        string? idempotencyKey,
        string requestFingerprint,
        CancellationToken ct
    )
    {
        var correlationId = Guid.NewGuid();
        return await _unitOfWork.ExecuteInTransactionAsync(
            async txCt =>
            {
                if (
                    activeHold is not null
                    && await _holds.TryReleaseAsync(session.TenantId, activeHold.Id, txCt) == 0
                )
                {
                    return Result.Failure<CancelGuestReservationResponse>(
                        Error.Conflict(
                            ErrorCodes.ConcurrencyConflict,
                            _l["booking.changeOperationConcurrent"]
                        )
                    );
                }

                if (
                    await _reservationRepository.TryTransitionStatusAsync(
                        reservation.Id,
                        source,
                        ReservationStatus.Cancelled,
                        txCt
                    ) == 0
                )
                {
                    return Result.Failure<CancelGuestReservationResponse>(
                        Error.Conflict(
                            ErrorCodes.ConcurrencyConflict,
                            _l["booking.changeOperationConcurrent"]
                        )
                    );
                }

                reservation.TransitionTo(ReservationStatus.Cancelled);

                if (source is ReservationStatus.Held or ReservationStatus.Confirmed)
                {
                    if (
                        !await ReleaseCapacityBucketsAsync(
                            session.TenantId,
                            reservation,
                            correlationId,
                            txCt
                        )
                    )
                    {
                        return Result.Failure<CancelGuestReservationResponse>(
                            Error.Conflict(
                                ErrorCodes.ConcurrencyConflict,
                                _l["booking.changeOperationConcurrent"]
                            )
                        );
                    }
                }

                // Record BookingStatusHistory with explicit non-Identity Guest actor (Correction 5)
                var reasonText = $"[Guest Portal] {reason}";

                await _historyRepository.AddAsync(
                    new BookingStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        TenantId = session.TenantId,
                        ReservationId = reservation.Id,
                        FromStatus = source,
                        ToStatus = ReservationStatus.Cancelled,
                        TransitionCode = "T13",
                        ActorId = null, // Strictly null for non-Identity actors
                        ActorType = "Guest",
                        GuestAccessId = access.Id,
                        Reason = reasonText,
                        CorrelationId = correlationId,
                    },
                    txCt
                );

                var result = Result.Success(
                    new CancelGuestReservationResponse(
                        reservation.ReservationNumber,
                        ReservationStatus.Cancelled.ToString()
                    )
                );

                if (!string.IsNullOrWhiteSpace(idempotencyKey))
                {
                    await _idempotencyRepository.AddAsync(
                        CreateGuestCancellationReceipt(
                            session.TenantId,
                            idempotencyKey,
                            result.Value,
                            requestFingerprint
                        ),
                        txCt
                    );
                }

                if (activeHold is not null)
                {
                    try
                    {
                        await _quota.ReleaseReservationAsync(
                            session.TenantId,
                            QuotaResourceTypes.Reservation,
                            txCt
                        );
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            ex,
                            "Quota release failed after guest cancellation for tenant {TenantId}.",
                            session.TenantId
                        );
                    }
                }

                _logger.LogInformation(
                    "Guest cancellation succeeded for ReservationId {ReservationId} by GuestAccessId {GuestAccessId}.",
                    reservation.Id,
                    access.Id
                );

                return result;
            },
            ct
        );
    }

    private async Task<bool> ReleaseCapacityBucketsAsync(
        Guid tenantId,
        Reservation reservation,
        Guid correlationId,
        CancellationToken ct
    )
    {
        var interval = new TimeInterval(
            DateTime.SpecifyKind(reservation.RequestedStartUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(reservation.RequestedEndUtc, DateTimeKind.Utc)
        );

        var allocationKeys = ConflictEvaluator.DeriveLockOrder([reservation.ResourceId], interval);

        foreach (var key in allocationKeys)
        {
            var bucket = await _bucketRepository.GetExistingAsync(
                tenantId,
                key.ResourceId,
                key.BucketStartUtc,
                ct
            );

            if (bucket is null || bucket.ConsumedQuantity < reservation.Quantity)
            {
                return false;
            }

            var updated = await _bucketRepository.TryApplyDeltaAsync(
                tenantId,
                key.ResourceId,
                key.BucketStartUtc,
                bucket.ConsumedQuantity - reservation.Quantity,
                bucket.Version,
                ct
            );

            if (updated != 1)
            {
                return false;
            }

            await _ledgerRepository.AddAsync(
                new CapacityLedgerEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceId = reservation.ResourceId,
                    ReservationId = reservation.Id,
                    BucketStartUtc = key.BucketStartUtc,
                    DeltaQuantity = -reservation.Quantity,
                    Reason = CapacityLedgerEntryReason.ReservationCancelled,
                },
                ct
            );
        }

        return true;
    }
}
