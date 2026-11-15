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
/// <item>Hold CAS <c>Active -&gt; Converted</c> — the linearization point (D-24). First, so a caller that
/// loses the race has written nothing, and so the window where the expiry job could still see an
/// Active hold for an already-Confirmed reservation never opens.</item>
/// <item>Reservation CAS <c>Held -&gt; Confirmed</c>, then ledger and history, then the idempotency
/// record — all in one transaction, so nothing partially commits.</item>
/// <item>Quota confirm (<c>Reserved-- / Used++</c>) AFTER the commit.</item>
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
public sealed partial class ConfirmReservationCommandHandler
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

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmReservationCommandHandler"/> class.
    /// </summary>
    /// <param name="reservationRepository">Repository for reservation aggregates.</param>
    /// <param name="bookingHoldRepository">Repository for temporary capacity holds.</param>
    /// <param name="idempotencyRepository">Repository for durable booking idempotency receipts.</param>
    /// <param name="historyRepository">Repository for booking status transition history.</param>
    /// <param name="ledgerRepository">Repository for capacity ledger entries.</param>
    /// <param name="quotaCounterService">Tenant reservation quota counter service.</param>
    /// <param name="idEncryption">Identifier encryption service.</param>
    /// <param name="unitOfWork">Venue module unit of work.</param>
    /// <param name="localizer">Shared localization service.</param>
    /// <param name="currentUser">Authenticated current user context.</param>
    /// <param name="clock">UTC clock provider.</param>
    /// <param name="logger">Handler diagnostic logger.</param>
    /// <param name="resources">Repository for schedulable resources.</param>
    /// <param name="scope">Operational scope authorization guard.</param>
    /// <param name="priceSnapshots">CatalogPricing price snapshot capture service.</param>
    /// <param name="slotPolicyValidator">Optional resource slot policy validator.</param>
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

    /// <summary>
    /// Confirms an active held reservation, binding its server price snapshot and converting quota allocation.
    /// </summary>
    /// <param name="request">Confirmation command payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Confirmed reservation and hold identifiers on success or replay; otherwise an error result.</returns>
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

        // Held only. The lifecycle matrix also permits PendingApproval -> Confirmed, but that edge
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

        return await ExecuteConfirmationTransactionAsync(
            tenantId.Value,
            reservation,
            resource,
            hold,
            priceQuoteId.Value,
            request.IdempotencyKey,
            requestFingerprint,
            ct
        );
    }
}
