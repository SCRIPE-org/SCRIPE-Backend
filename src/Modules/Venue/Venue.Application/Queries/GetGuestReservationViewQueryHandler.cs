using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Venue.Application.DTOs;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handles <see cref="GetGuestReservationViewQuery"/> requests to render the token-authenticated guest reservation portal view.
/// </summary>
public sealed class GetGuestReservationViewQueryHandler
    : IRequestHandler<GetGuestReservationViewQuery, Result<GuestReservationResponse>>
{
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IFacilityResourceProfileReader _profileReader;
    private readonly IFacilityRepository _facilityRepository;
    private readonly IVenueProfileRepository _venueProfileRepository;
    private readonly IContactReader _contactReader;
    private readonly IFinanceReservationSummaryReader? _financeReader;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;
    private readonly IFeatureChecker? _featureChecker;
    private readonly ILogger<GetGuestReservationViewQueryHandler> _logger;
    private readonly ILocalizer _l;

    /// <summary>Initializes a new instance of the <see cref="GetGuestReservationViewQueryHandler"/> for DI composition.</summary>
    [ActivatorUtilitiesConstructor]
    public GetGuestReservationViewQueryHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IContactReader contactReader,
        ILogger<GetGuestReservationViewQueryHandler> logger,
        ILocalizer localizer,
        IFinanceReservationSummaryReader? financeReader = null,
        ICommercialCapabilityResolver? capabilityResolver = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _profileReader = profileReader;
        _facilityRepository = facilityRepository;
        _venueProfileRepository = venueProfileRepository;
        _contactReader = contactReader;
        _financeReader = financeReader;
        _capabilityResolver = capabilityResolver;
        _featureChecker = featureChecker;
        _logger = logger;
        _l = localizer;
    }

    /// <summary>Initializes a new instance of the <see cref="GetGuestReservationViewQueryHandler"/>.</summary>
    public GetGuestReservationViewQueryHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IContactReader contactReader,
        IFinanceReservationSummaryReader? financeReader,
        ILogger<GetGuestReservationViewQueryHandler> logger,
        ILocalizer localizer
    )
        : this(
            accessRepository,
            reservationRepository,
            resourceRepository,
            profileReader,
            facilityRepository,
            venueProfileRepository,
            contactReader,
            logger,
            localizer,
            financeReader
        ) { }

    /// <summary>Builds the token-authenticated guest reservation portal view.</summary>
    public async Task<Result<GuestReservationResponse>> Handle(
        GetGuestReservationViewQuery request,
        CancellationToken ct
    )
    {
        var session = request.Session;
        var nowUtc = DateTime.UtcNow;

        var access = await _accessRepository.GetByIdAsync(session.GuestAccessId, ct);
        if (
            access is null
            || !access.IsValid(nowUtc)
            || !access.CanPerform("View")
            || access.TenantId != session.TenantId
            || access.ReservationId != session.ReservationId
        )
        {
            _logger.LogWarning("Guest reservation query rejected: invalid or expired session.");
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
                "Guest reservation query denied: required Venue entitlement disabled or feature checker unavailable (TenantId {TenantId}, GuestAccessId {GuestAccessId}).",
                session.TenantId,
                access.Id
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["guest.featureNotLicensed"]);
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

        if (venueProfile is null || !venueProfile.EnableGuestExperience)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var contactResult = await _contactReader.GetByIdAsync(
            session.TenantId,
            reservation.CustomerContactId,
            ct
        );
        var customerName = contactResult.IsSuccess ? contactResult.Value.DisplayName : null;

        var financialSummary = await GuestFinancialSummaryResolver.ResolveAsync(
            session.TenantId,
            reservation,
            _financeReader,
            _capabilityResolver,
            ct
        );

        var canCancel =
            access.CanPerform("Cancel")
            && venueProfile.ExposeCancellationToGuests
            && reservation.CanTransitionTo(ReservationStatus.Cancelled);
        var allowedActions =
            access.CanPerform("Cancel") && canCancel
                ? new[] { "View", "Cancel" }
                : new[] { "View" };

        return Result.Success(
            new GuestReservationResponse(
                ReservationNumber: reservation.ReservationNumber,
                VenueName: venueProfile.Name,
                FacilityName: facility?.Name ?? venueProfile.Name,
                ResourceName: resource.Name,
                StartUtc: reservation.RequestedStartUtc,
                EndUtc: reservation.RequestedEndUtc,
                TimeZoneId: resource.SlotPolicy?.TimeZoneId ?? "UTC",
                Status: reservation.Status.ToString(),
                Quantity: reservation.Quantity,
                CustomerName: customerName,
                FinancialSummary: financialSummary,
                AllowedActions: allowedActions,
                CanCancel: canCancel,
                Instructions: venueProfile.Description
            )
        );
    }
}
