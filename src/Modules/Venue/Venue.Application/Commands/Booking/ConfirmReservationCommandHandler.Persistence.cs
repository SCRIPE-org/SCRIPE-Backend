using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Transactional hold-conversion, optional price snapshot binding, and commercial settlement
/// persistence helpers for <see cref="ConfirmReservationCommandHandler"/>.
/// </summary>
public sealed partial class ConfirmReservationCommandHandler
{
    private async Task<Result<ConfirmReservationResult>> ExecuteConfirmationTransactionAsync(
        Guid tenantId,
        Reservation reservation,
        SchedulableResource resource,
        BookingHold hold,
        CommercialConfirmationPlan plan,
        string idempotencyKey,
        string requestFingerprint,
        CancellationToken ct
    )
    {
        Guid? committedPriceSnapshotId = null;
        var lostHoldRace = false;
        var siteId = await ResolveSiteIdAsync(tenantId, resource.FacilityResourceProfileId, ct);

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<
            Result<ConfirmReservationResult>
        >(
            async token =>
            {
                committedPriceSnapshotId = null;
                lostHoldRace = false;

                var converted = await _bookingHoldRepository.TryConvertAsync(
                    tenantId,
                    hold.Id,
                    _clock.UtcNow,
                    token
                );
                if (converted == 0)
                {
                    lostHoldRace = true;
                    return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.noActiveHold"]);
                }

                Guid? priceSnapshotId = null;
                string? committedCurrencyCode = null;
                decimal? committedTotalAmount = null;
                if (plan.PriceQuoteId.HasValue && _priceSnapshots is not null)
                {
                    var snapshot = await _priceSnapshots.CapturePendingAsync(
                        new PriceSnapshotCaptureRequest(
                            tenantId,
                            plan.PriceQuoteId.Value,
                            reservation.Id,
                            reservation.ResourceId,
                            reservation.PayerContactId,
                            reservation.Quantity,
                            reservation.RequestedStartUtc,
                            reservation.RequestedEndUtc,
                            idempotencyKey,
                            _currentUser.Id
                        ),
                        token
                    );
                    if (!snapshot.IsSuccess)
                    {
                        return Result.Failure<ConfirmReservationResult>(snapshot.Error);
                    }

                    priceSnapshotId = snapshot.Value.PriceSnapshotId;
                    committedCurrencyCode = snapshot.Value.CurrencyCode;
                    committedTotalAmount = snapshot.Value.GrandTotal;
                    var snapshotBound = await _reservationRepository.TryBindPriceSnapshotAsync(
                        reservation.Id,
                        priceSnapshotId.Value,
                        token
                    );
                    if (snapshotBound == 0)
                    {
                        return Error.Conflict(
                            ErrorCodes.OperationConflict,
                            _l["booking.notEligibleForConfirmation"]
                        );
                    }

                    reservation.PriceSnapshotId = priceSnapshotId;
                }

                var transitioned = await _reservationRepository.TryTransitionStatusAsync(
                    reservation.Id,
                    ReservationStatus.Held,
                    ReservationStatus.Confirmed,
                    token
                );
                if (transitioned == 0)
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["booking.notEligibleForConfirmation"]
                    );
                }

                reservation.TransitionTo(ReservationStatus.Confirmed);
                reservation.EstablishCommercialCommitment(
                    plan.SettlementMode,
                    resource.FacilityResourceProfileId,
                    branchId: null,
                    siteId: siteId,
                    departmentId: null,
                    currencyCode: committedCurrencyCode,
                    totalAmount: committedTotalAmount
                        ?? (
                            plan.SettlementMode
                            == Core.Domain.Enums.CommercialSettlementMode.FreeNonCommercial
                                ? 0m
                                : null
                        ),
                    idempotencyKey: idempotencyKey,
                    inlineExternalReference: plan.ExternalSettlementReference,
                    confirmedByActorId: _currentUser.Id,
                    utcNow: _clock.UtcNow
                );

                if (priceSnapshotId.HasValue)
                {
                    reservation.RecordCommercialSnapshotBound(
                        resource.FacilityResourceProfileId,
                        branchId: null,
                        siteId: siteId,
                        departmentId: null
                    );
                }

                await _ledgerRepository.AddAsync(
                    new CapacityLedgerEntry
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ResourceId = reservation.ResourceId,
                        ReservationId = reservation.Id,
                        BookingHoldId = hold.Id,
                        BucketStartUtc = reservation.RequestedStartUtc,
                        DeltaQuantity = 0,
                        Reason = CapacityLedgerEntryReason.HoldConverted,
                    },
                    token
                );

                await _historyRepository.AddAsync(
                    new BookingStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ReservationId = reservation.Id,
                        FromStatus = ReservationStatus.Held,
                        ToStatus = ReservationStatus.Confirmed,
                        TransitionCode = "T06",
                        ActorId = _currentUser.Id,
                        ActorType = "Staff",
                        CorrelationId = Guid.NewGuid(),
                    },
                    token
                );

                var successResult = Result.Success(
                    new ConfirmReservationResult(
                        _idEncryption.Encrypt(reservation.Id),
                        _idEncryption.Encrypt(hold.Id),
                        reservation.SettlementMode,
                        reservation.ExternalSettlementStatus,
                        reservation.ExternalSettlementReference
                    )
                );

                var receipt = new ConfirmReservationIdempotencyReceipt(
                    IdempotencyFingerprintVersion,
                    requestFingerprint,
                    successResult.Value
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

                committedPriceSnapshotId = priceSnapshotId;
                return successResult;
            },
            ct
        );

        if (lostHoldRace)
        {
            var winner = await _idempotencyRepository.GetAsync(OperationName, idempotencyKey, ct);
            if (winner is not null)
            {
                return ReplayConfirm(winner, reservation.Id, requestFingerprint);
            }

            return txResult;
        }

        if (txResult.IsSuccess)
        {
            if (committedPriceSnapshotId.HasValue && _priceSnapshots is not null)
            {
                await MarkPriceSnapshotBoundAsync(
                    tenantId,
                    committedPriceSnapshotId.Value,
                    reservation.Id,
                    ct
                );
            }

            // After the commit, and outside it. Quota confirm has no inverse and applies to all
            // confirmed bookings regardless of commercial settlement mode.
            await ConfirmQuotaSlotAsync(tenantId, reservation.Id, ct);
        }

        return txResult;
    }

    private async Task ConfirmQuotaSlotAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct
    )
    {
        try
        {
            await _quotaCounterService.ConfirmReservationAsync(tenantId, QuotaResourceType, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Reservation {ReservationId} was confirmed and committed for tenant {TenantId}, but the quota "
                    + "confirmation ({ResourceType}) failed. RECONCILIATION REQUIRED.",
                reservationId,
                tenantId,
                QuotaResourceType
            );
        }
    }

    private async Task MarkPriceSnapshotBoundAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        Guid reservationId,
        CancellationToken ct
    )
    {
        if (_priceSnapshots is null)
        {
            return;
        }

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
                    "Reservation {ReservationId} committed for tenant {TenantId}, but price snapshot {PriceSnapshotId} "
                        + "could not be marked bound. Code={ErrorCode}; reconciliation required.",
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
                "Reservation {ReservationId} committed for tenant {TenantId}, but price snapshot {PriceSnapshotId} "
                    + "could not be marked bound; reconciliation required.",
                reservationId,
                tenantId,
                priceSnapshotId
            );
        }
    }
}
