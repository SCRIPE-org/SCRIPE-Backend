using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;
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
/// <item>Reservation CAS <c>Held -&gt; Confirmed</c> (plus optional snapshot capture/binding when
/// CatalogPricing is active and settlement mode persistence), ledger, history, and idempotency
/// record — all in one transaction, so nothing partially commits.</item>
/// <item>Quota confirm (<c>Reserved-- / Used++</c>) AFTER the commit.</item>
/// </list>
/// </summary>
public sealed partial class ConfirmReservationCommandHandler
    : IRequestHandler<ConfirmReservationCommand, Result<ConfirmReservationResult>>
{
    private const string OperationName = "ResourceSchedulingBooking.ConfirmReservation";
    private const string ConfirmPermission = "reservations.confirm";
    private const string QuotaResourceType = QuotaResourceTypes.Reservation;
    private const int IdempotencyFingerprintVersion = 2;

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
    private readonly IPriceSnapshotCaptureService? _priceSnapshots;
    private readonly IBookingSlotPolicyValidator? _slotPolicyValidator;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;
    private readonly IFacilityResourceProfileReader? _facilityProfiles;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmReservationCommandHandler"/> class.
    /// </summary>
    [ActivatorUtilitiesConstructor]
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
        IPriceSnapshotCaptureService? priceSnapshots = null,
        IBookingSlotPolicyValidator? slotPolicyValidator = null,
        ICommercialCapabilityResolver? capabilityResolver = null,
        IFacilityResourceProfileReader? facilityProfiles = null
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
        _capabilityResolver = capabilityResolver;
        _facilityProfiles = facilityProfiles;
    }

    /// <summary>
    /// Confirms an active held reservation, negotiating capability-aware settlement and converting quota allocation.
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
        // current tenant's authoritative Venue data and re-check its live operational scope first.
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
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var planResult = await ResolveCommercialPlanAsync(tenantId.Value, request, ct);
        if (!planResult.IsSuccess)
        {
            return Result.Failure<ConfirmReservationResult>(planResult.Error);
        }

        var plan = planResult.Value;
        var requestFingerprint = CreateRequestFingerprint(
            reservationId.Value,
            plan.PriceQuoteId,
            plan.SettlementMode,
            plan.ExternalSettlementReference
        );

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

        if (reservation.Status != ReservationStatus.Held)
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.notEligibleForConfirmation"]
            );
        }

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
            plan,
            request.IdempotencyKey,
            requestFingerprint,
            ct
        );
    }
}
