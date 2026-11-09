using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Handler for <see cref="ConfirmReservationCommand"/> (T06) — VEN-11A.3.
///
/// Three stores are involved and they cannot share a transaction: the RSB context, Entitlements'
/// own context behind <see cref="IQuotaCounterService"/>, and the idempotency record (which lives in
/// the RSB transaction). The ordering below is the design, not an accident:
///
/// <list type="number">
/// <item>Hold CAS <c>Active → Converted</c> — the linearization point (D-24). First, so a caller that
/// loses the race has written nothing, and so the window where the expiry job could still see an
/// Active hold for an already-Confirmed reservation never opens.</item>
/// <item>Reservation CAS <c>Held → Confirmed</c>, then ledger and history, then the idempotency
/// record — all in one transaction, so nothing partially commits.</item>
/// <item>Quota confirm (<c>Reserved── / Used++</c>) AFTER the commit.</item>
/// </list>
///
/// Step 3's placement is the asymmetry worth understanding. <c>CreateHoldCommandHandler</c> reserves
/// quota BEFORE its capacity work because a reserve has an inverse — it can release on failure. A
/// confirm has none: nothing decrements <c>Used</c> back. Confirming before the commit would
/// therefore strand <c>Used</c> on a booking that rolled back, so it runs after, and a failure there
/// leaves the booking standing and is logged for reconciliation (VEN-11B). That is deliberate: the
/// customer has been told their booking is confirmed, and a counter one slot out of step must not
/// unmake it. Matches D-23's "ReconciliationRequired" posture and the same choice
/// <c>BookingHoldExpiryJob</c> makes for its own quota release.
/// </summary>
public sealed class ConfirmReservationCommandHandler
    : IRequestHandler<ConfirmReservationCommand, Result<ConfirmReservationResult>>
{
    private const string OperationName = "ResourceSchedulingBooking.ConfirmReservation";
    private const string ConfirmPermission = "reservations.confirm";
    private const string QuotaResourceType = QuotaResourceTypes.Reservation;
    private const int IdempotencyFingerprintVersion = 1;

    private readonly IReservationRepository _reservationRepository;
    private readonly IBookingHoldRepository _bookingHoldRepository;
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepository;
    private readonly IBookingStatusHistoryRepository _historyRepository;
    private readonly ICapacityLedgerEntryRepository _ledgerRepository;
    private readonly IQuotaCounterService _quotaCounterService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<ConfirmReservationCommandHandler> _logger;
    private readonly ISchedulableResourceRepository _resources;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly IPriceSnapshotCaptureService _priceSnapshots;
    private readonly IBookingSlotPolicyValidator? _slotPolicyValidator;

    public ConfirmReservationCommandHandler(
        IReservationRepository reservationRepository,
        IBookingHoldRepository bookingHoldRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IQuotaCounterService quotaCounterService,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        ILogger<ConfirmReservationCommandHandler> logger,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope,
        IPriceSnapshotCaptureService priceSnapshots,
        IBookingSlotPolicyValidator? slotPolicyValidator = null
    )
    {
        _reservationRepository = reservationRepository;
        _bookingHoldRepository = bookingHoldRepository;
        _idempotencyRepository = idempotencyRepository;
        _historyRepository = historyRepository;
        _ledgerRepository = ledgerRepository;
        _quotaCounterService = quotaCounterService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _clock = clock;
        _logger = logger;
        _resources = resources;
        _scope = scope;
        _priceSnapshots = priceSnapshots;
        _slotPolicyValidator = slotPolicyValidator;
    }

    public async Task<Result<ConfirmReservationResult>> Handle(
        ConfirmReservationCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // D-21: re-resolved from trusted server context at execution, before any write.
        if (!_currentUser.HasPermission(ConfirmPermission))
        {
            // Actor/tenant/operation/correlation only — never resource or customer detail.
            _logger.LogWarning(
                "Reservation confirm denied: actor {ActorId} tenant {TenantId} lacks permission {Permission} (correlation {CorrelationId}).",
                _currentUser.Id,
                tenantId,
                ConfirmPermission,
                Guid.NewGuid()
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["booking.permissionDenied"]);
        }

        var idempotencyKeyResult = IdempotencyKey.Create(
            tenantId.Value,
            OperationName,
            request.IdempotencyKey
        );
        if (!idempotencyKeyResult.IsSuccess)
        {
            return Result.Failure<ConfirmReservationResult>(idempotencyKeyResult.Error);
        }

        var reservationId = _idEncryption.TryDecrypt(request.ReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        // A receipt is an execution cache, not an authorization cache. Resolve the target from the
        // current tenant's authoritative Venue data and re-check its live operational scope before
        // returning any stored response. This intentionally avoids re-running mutable booking rules.
        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation == null || reservation.IsDeleted || reservation.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resources.GetByIdAsync(reservation.ResourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));

        if (string.IsNullOrWhiteSpace(request.PriceQuoteId))
        {
            return Error.Validation(ErrorCodes.Required, _l["booking.priceQuoteRequired"]);
        }

        var priceQuoteId = _idEncryption.TryDecrypt(request.PriceQuoteId);
        if (!priceQuoteId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("priceQuote") }]
            );
        }

        var requestFingerprint = CreateRequestFingerprint(reservationId.Value, priceQuoteId.Value);

        // D-09: a replay returns the original result without reconfirming or double-counting quota,
        // but only after current target authorization has been established.
        var existingRecord = await _idempotencyRepository.GetAsync(
            OperationName,
            request.IdempotencyKey,
            ct
        );
        if (existingRecord is not null)
        {
            return ReplayConfirm(existingRecord, reservationId.Value, requestFingerprint);
        }

        if (_slotPolicyValidator is not null)
        {
            var slotValidation = await _slotPolicyValidator.ValidateSlotAsync(
                resource,
                reservation.RequestedStartUtc,
                reservation.RequestedEndUtc,
                ct
            );
            if (!slotValidation.IsSuccess)
            {
                return Result.Failure<ConfirmReservationResult>(slotValidation.Error);
            }
        }

        // Held only. The lifecycle matrix also permits PendingApproval → Confirmed, but that edge
        // belongs to T05's approval command with its own permission — accepting it here would let
        // this endpoint confirm an override that was never approved. An already-Confirmed
        // reservation reaching this point under a fresh key is a genuine double confirm, and is
        // refused here rather than absorbed.
        if (reservation.Status != ReservationStatus.Held)
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.notEligibleForConfirmation"]
            );
        }

        // The hold is what holds the capacity. This lookup intentionally means persisted Active,
        // not merely unexpired: expired-but-unswept rows still consume capacity and quota. The
        // authoritative live-at-confirmation check belongs in the conversion CAS below.
        var hold = await _bookingHoldRepository.GetActiveByReservationIdAsync(reservation.Id, ct);
        if (hold is null)
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.noActiveHold"]);
        }

        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            // D-24 linearization point. Deliberately before the reservation transition: whichever
            // caller wins this owns the confirmation, and a loser has nothing to unwind. The
            // persisted expiry predicate is part of the same UPDATE, so an active row at or before
            // its expiry boundary cannot be converted merely because the sweep has not run yet.
            var converted = await _bookingHoldRepository.TryConvertAsync(
                tenantId.Value,
                hold.Id,
                _clock.UtcNow,
                ct
            );
            if (converted == 0)
            {
                // Lost to a concurrent confirm, or the expiry job took the hold first. Not cached
                // against the idempotency key — a replay should re-observe live state rather than be
                // bound permanently to this failure.
                await _unitOfWork.RollbackTransactionAsync(ct);
                var winner = await _idempotencyRepository.GetAsync(
                    OperationName,
                    request.IdempotencyKey,
                    ct
                );
                if (winner is not null)
                {
                    return ReplayConfirm(winner, reservationId.Value, requestFingerprint);
                }

                return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.noActiveHold"]);
            }

            var snapshot = await _priceSnapshots.CapturePendingAsync(
                new PriceSnapshotCaptureRequest(
                    tenantId.Value,
                    priceQuoteId.Value,
                    reservation.Id,
                    reservation.ResourceId,
                    reservation.PayerPartyId,
                    reservation.Quantity,
                    reservation.RequestedStartUtc,
                    reservation.RequestedEndUtc,
                    request.IdempotencyKey,
                    _currentUser.Id
                ),
                ct
            );
            if (!snapshot.IsSuccess)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Result.Failure<ConfirmReservationResult>(snapshot.Error);
            }

            var priceSnapshotId = snapshot.Value.PriceSnapshotId;
            var snapshotBound = await _reservationRepository.TryBindPriceSnapshotAsync(
                reservation.Id,
                priceSnapshotId,
                ct
            );
            if (snapshotBound == 0)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.notEligibleForConfirmation"]
                );
            }

            // ExecuteUpdate does not update the tracked reservation used below for audit/result.
            reservation.PriceSnapshotId = priceSnapshotId;

            var transitioned = await _reservationRepository.TryTransitionStatusAsync(
                reservation.Id,
                ReservationStatus.Held,
                ReservationStatus.Confirmed,
                ct
            );
            if (transitioned == 0)
            {
                // Unreachable while the hold CAS above is the only route to Confirmed, but kept for
                // the same reason CreateHoldCommandHandler keeps its equivalent: a future command
                // that moves a reservation off Held must not have its transition silently overwritten.
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.notEligibleForConfirmation"]
                );
            }

            // ExecuteUpdate does not feed the change tracker; bring the tracked instance back in line
            // through the domain guard rather than by assignment (VEN-05).
            reservation.TransitionTo(ReservationStatus.Confirmed);

            // The outbox event is attached to the tracked reservation and therefore persists in the
            // same RSB transaction as T06/history/idempotency. Finance consumes it asynchronously;
            // no Finance persistence or distributed transaction crosses this boundary.
            reservation.RecordCommercialSnapshotBound(resource.FacilityResourceProfileId);

            // Zero delta on purpose: confirmation transfers an allocation rather than changing one.
            // Recorded so the ledger can explain why this hold went inactive without a release.
            await _ledgerRepository.AddAsync(
                new CapacityLedgerEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    ResourceId = reservation.ResourceId,
                    ReservationId = reservation.Id,
                    BookingHoldId = hold.Id,
                    BucketStartUtc = reservation.RequestedStartUtc,
                    DeltaQuantity = 0,
                    Reason = CapacityLedgerEntryReason.HoldConverted,
                },
                ct
            );

            await _historyRepository.AddAsync(
                new BookingStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    ReservationId = reservation.Id,
                    FromStatus = ReservationStatus.Held,
                    ToStatus = ReservationStatus.Confirmed,
                    TransitionCode = "T06",
                    ActorId = _currentUser.Id,
                    ActorType = "Staff",
                    CorrelationId = Guid.NewGuid(),
                },
                ct
            );

            var successResult = Result.Success(
                new ConfirmReservationResult(
                    _idEncryption.Encrypt(reservation.Id),
                    _idEncryption.Encrypt(hold.Id)
                )
            );

            var receipt = new ConfirmReservationIdempotencyReceipt(
                IdempotencyFingerprintVersion,
                requestFingerprint,
                successResult.Value
            );
            await _idempotencyRepository.AddAsync(
                BookingIdempotencyRecordMapper.ToRecord(
                    tenantId.Value,
                    OperationName,
                    request.IdempotencyKey,
                    Result.Success(receipt)
                ),
                ct
            );

            await _unitOfWork.CommitTransactionAsync(ct);

            await MarkPriceSnapshotBoundAsync(tenantId.Value, priceSnapshotId, reservation.Id, ct);

            // After the commit, and outside it. See the class doc: a quota confirm has no inverse, so
            // it must not run before a transaction that might still roll back.
            await ConfirmQuotaSlotAsync(tenantId.Value, reservation.Id, ct);

            return successResult;
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }

    /// <summary>
    /// Moves the tenant's quota slot from held to consumed. Failures are logged, never rethrown: by
    /// the time this runs the booking is durably committed and the caller has been told it is
    /// confirmed. Undoing that over a counter discrepancy would be the worse outcome — the counter is
    /// repairable by reconciliation, a retracted confirmation is not.
    /// </summary>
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
                    + "confirmation ({ResourceType}) failed. The counter now holds a stale reserved slot and understates "
                    + "usage by one; RECONCILIATION REQUIRED. The booking itself is valid and must not be reversed.",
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
