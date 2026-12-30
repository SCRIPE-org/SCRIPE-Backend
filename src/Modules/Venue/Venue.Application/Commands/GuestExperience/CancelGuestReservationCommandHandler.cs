using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.DTOs;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Handles reservation cancellation initiated through an authenticated guest portal session.
/// </summary>
public sealed partial class CancelGuestReservationCommandHandler
    : IRequestHandler<CancelGuestReservationCommand, Result<CancelGuestReservationResponse>>
{
    private const string OperationName = "Venue.GuestCancelReservation";
    private const string ReceiptValueTypeName = "Venue.GuestCancelReservation.Receipt.v1";
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IFacilityResourceProfileReader _profileReader;
    private readonly IFacilityRepository _facilityRepository;
    private readonly IVenueProfileRepository _venueProfileRepository;
    private readonly IBookingHoldRepository _holds;
    private readonly IBookingStatusHistoryRepository _historyRepository;
    private readonly ICapacityLedgerEntryRepository _ledgerRepository;
    private readonly IResourceCapacityBucketRepository _bucketRepository;
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepository;
    private readonly IQuotaCounterService _quota;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IFeatureChecker? _featureChecker;
    private readonly ILogger<CancelGuestReservationCommandHandler> _logger;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="CancelGuestReservationCommandHandler"/> class for DI composition.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public CancelGuestReservationCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IBookingHoldRepository holds,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IQuotaCounterService quota,
        IVenueUnitOfWork unitOfWork,
        ILogger<CancelGuestReservationCommandHandler> logger,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _profileReader = profileReader;
        _facilityRepository = facilityRepository;
        _venueProfileRepository = venueProfileRepository;
        _holds = holds;
        _historyRepository = historyRepository;
        _ledgerRepository = ledgerRepository;
        _bucketRepository = bucketRepository;
        _idempotencyRepository = idempotencyRepository;
        _quota = quota;
        _unitOfWork = unitOfWork;
        _featureChecker = featureChecker;
        _logger = logger;
        _l = localizer;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CancelGuestReservationCommandHandler"/> class.
    /// </summary>
    public CancelGuestReservationCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IBookingHoldRepository holds,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IQuotaCounterService quota,
        IVenueUnitOfWork unitOfWork,
        ILogger<CancelGuestReservationCommandHandler> logger,
        ILocalizer localizer
    )
        : this(
            accessRepository,
            reservationRepository,
            resourceRepository,
            profileReader,
            facilityRepository,
            venueProfileRepository,
            holds,
            historyRepository,
            ledgerRepository,
            bucketRepository,
            idempotencyRepository,
            quota,
            unitOfWork,
            logger,
            localizer,
            featureChecker: null
        ) { }

    /// <summary>
    /// Cancels the reservation bound to the authenticated guest session while enforcing channel exposure, idempotency, and capacity release.
    /// </summary>
    /// <param name="request">Guest cancellation command payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Updated reservation status summary on success or replay; otherwise an error result.</returns>
    public async Task<Result<CancelGuestReservationResponse>> Handle(
        CancelGuestReservationCommand request,
        CancellationToken ct
    )
    {
        var session = request.Session;
        var nowUtc = DateTime.UtcNow;

        var access = await _accessRepository.GetByIdAsync(session.GuestAccessId, ct);
        if (
            access is null
            || !access.IsValid(nowUtc)
            || access.TenantId != session.TenantId
            || access.ReservationId != session.ReservationId
        )
        {
            _logger.LogWarning(
                "Guest cancellation rejected: GuestAccessId {GuestAccessId} is invalid or expired.",
                session.GuestAccessId
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        // Fail closed when the feature checker is absent or either required Venue entitlement is off.
        // Evaluated after session validation so invalid or expired credentials never leak entitlement state.
        if (
            _featureChecker is null
            || !await _featureChecker.IsEnabledAsync(session.TenantId, "Venue.Enabled", ct)
            || !await _featureChecker.IsEnabledAsync(
                session.TenantId,
                "Venue.GuestExperience.Enabled",
                ct
            )
        )
        {
            _logger.LogWarning(
                "Guest cancellation denied: required Venue entitlement disabled or feature checker unavailable (TenantId {TenantId}, GuestAccessId {GuestAccessId}).",
                session.TenantId,
                access.Id
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["guest.featureNotLicensed"]);
        }

        if (!access.CanPerform("Cancel"))
        {
            _logger.LogWarning(
                "Guest cancellation rejected: GuestAccessId {GuestAccessId} credential does not grant Cancel action.",
                access.Id
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["guest.cancellationDisabled"]);
        }

        var reservation = await _reservationRepository.GetByIdAsync(session.ReservationId, ct);
        if (
            reservation is null
            || reservation.TenantId != session.TenantId
            || reservation.IsDeleted
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var reason = NormalizeCancellationReason(request.Reason);
        var requestFingerprint = ComputeCancellationFingerprint(
            session.TenantId,
            reservation.Id,
            reason
        );

        var replayResult = await TryReplayAsync(
            request.IdempotencyKey,
            reservation.ReservationNumber,
            requestFingerprint,
            ct
        );
        if (replayResult is not null)
        {
            return replayResult;
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (resource is null || resource.TenantId != session.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var profileSummaryResult = await _profileReader.GetByIdAsync(
            session.TenantId,
            resource.FacilityResourceProfileId,
            ct
        );
        var facility = profileSummaryResult.IsSuccess
            ? await _facilityRepository.GetByIdAsync(profileSummaryResult.Value.FacilityId, ct)
            : null;
        var venueProfile =
            facility != null
                ? await _venueProfileRepository.GetByIdAsync(facility.VenueProfileId, ct)
                : null;

        // Channel exposure check
        if (
            venueProfile is null
            || !venueProfile.EnableGuestExperience
            || !venueProfile.ExposeCancellationToGuests
        )
        {
            _logger.LogWarning(
                "Guest cancellation denied: channel exposure disabled for venue {VenueId} (GuestAccessId {GuestAccessId}).",
                venueProfile?.Id,
                access.Id
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["guest.cancellationDisabled"]);
        }

        // Authoritative booking lifecycle rule check
        var source = reservation.Status;
        if (source == ReservationStatus.Cancelled)
        {
            return Result.Success(
                new CancelGuestReservationResponse(
                    reservation.ReservationNumber,
                    ReservationStatus.Cancelled.ToString()
                )
            );
        }

        if (!reservation.CanTransitionTo(ReservationStatus.Cancelled))
        {
            _logger.LogWarning(
                "Guest cancellation conflict: reservation {ReservationId} status {Status} cannot transition to Cancelled.",
                reservation.Id,
                source
            );
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.notEligibleForCancellation"]
            );
        }

        BookingHold? activeHold = null;
        if (source == ReservationStatus.Held)
        {
            activeHold = await _holds.GetActiveByReservationIdAsync(reservation.Id, ct);
        }

        return await ExecuteCancellationTransactionAsync(
            session,
            access,
            reservation,
            source,
            activeHold,
            reason,
            request.IdempotencyKey,
            requestFingerprint,
            ct
        );
    }
}
