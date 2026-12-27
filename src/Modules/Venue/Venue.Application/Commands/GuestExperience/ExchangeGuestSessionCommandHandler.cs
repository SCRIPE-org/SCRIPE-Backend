using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.DTOs;
using Venue.Application.Services;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Exchanges an unauthenticated fragment bearer token for an authenticated, short-lived guest reservation session.
/// </summary>
public sealed partial class ExchangeGuestSessionCommandHandler
    : IRequestHandler<ExchangeGuestSessionCommand, Result<ExchangeGuestSessionResponse>>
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
    private readonly IFeatureChecker _featureChecker;
    private readonly GuestSessionTokenService _sessionService;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILogger<ExchangeGuestSessionCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExchangeGuestSessionCommandHandler"/> class for DI composition.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public ExchangeGuestSessionCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IContactReader contactReader,
        IFeatureChecker featureChecker,
        GuestSessionTokenService sessionService,
        IVenueUnitOfWork unitOfWork,
        ILogger<ExchangeGuestSessionCommandHandler> logger,
        ILocalizer localizer,
        IFinanceReservationSummaryReader? financeReader = null,
        IHttpContextAccessor? httpContextAccessor = null,
        ICommercialCapabilityResolver? capabilityResolver = null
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
        _sessionService = sessionService;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _l = localizer;
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExchangeGuestSessionCommandHandler"/> class.
    /// </summary>
    public ExchangeGuestSessionCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IContactReader contactReader,
        IFinanceReservationSummaryReader? financeReader,
        IFeatureChecker featureChecker,
        GuestSessionTokenService sessionService,
        IVenueUnitOfWork unitOfWork,
        ILogger<ExchangeGuestSessionCommandHandler> logger,
        ILocalizer localizer,
        IHttpContextAccessor? httpContextAccessor = null
    )
        : this(
            accessRepository,
            reservationRepository,
            resourceRepository,
            profileReader,
            facilityRepository,
            venueProfileRepository,
            contactReader,
            featureChecker,
            sessionService,
            unitOfWork,
            logger,
            localizer,
            financeReader,
            httpContextAccessor
        ) { }

    /// <summary>
    /// Validates the guest bearer token, verifies tenant entitlements and venue exposure, records access telemetry, and returns a guest session view.
    /// </summary>
    /// <param name="request">Session exchange command containing the raw fragment token.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Authenticated guest session payload and transport-safe reservation summary, or not found when invalid.</returns>
    public async Task<Result<ExchangeGuestSessionResponse>> Handle(
        ExchangeGuestSessionCommand request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(request.Token.Trim()))
        );
        var access = await _accessRepository.GetByTokenHashAsync(tokenHash, ct);
        var nowUtc = DateTime.UtcNow;

        if (access is null || !access.IsValid(nowUtc) || !access.CanPerform("View"))
        {
            _logger.LogWarning("Guest access denied: credential invalid, expired, or revoked.");
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var tenantId = access.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            _logger.LogWarning(
                "Guest access denied: missing tenant context on GuestAccessId {GuestAccessId}.",
                access.Id
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        // Establish scoped tenant context for subsequent query evaluation
        if (_httpContextAccessor?.HttpContext is not null)
        {
            _httpContextAccessor.HttpContext.Items["GuestTenantId"] = tenantId.Value;
        }

        // Verify both master module and guest-experience feature entitlements for this tenant.
        var isVenueEnabled = await _featureChecker.IsEnabledAsync(
            tenantId.Value,
            "Venue.Enabled",
            ct
        );
        var isGuestExperienceEnabled =
            isVenueEnabled
            && await _featureChecker.IsEnabledAsync(
                tenantId.Value,
                "Venue.GuestExperience.Enabled",
                ct
            );
        if (!isGuestExperienceEnabled)
        {
            _logger.LogWarning(
                "Guest access denied: tenant {TenantId} is not entitled to Venue.Enabled / Venue.GuestExperience.Enabled (GuestAccessId {GuestAccessId}).",
                tenantId.Value,
                access.Id
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var reservation = await _reservationRepository.GetByIdAsync(access.ReservationId, ct);
        if (reservation is null || reservation.TenantId != tenantId.Value || reservation.IsDeleted)
        {
            _logger.LogWarning(
                "Guest access denied: reservation {ReservationId} not found in tenant {TenantId} (GuestAccessId {GuestAccessId}).",
                access.ReservationId,
                tenantId.Value,
                access.Id
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (resource is null || resource.TenantId != tenantId.Value || resource.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var profileSummaryResult = await _profileReader.GetByIdAsync(
            tenantId.Value,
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

        // Verify operational configuration
        if (venueProfile is null || !venueProfile.EnableGuestExperience)
        {
            _logger.LogWarning(
                "Guest access denied: venue {VenueId} has guest experience disabled (GuestAccessId {GuestAccessId}).",
                venueProfile?.Id,
                access.Id
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        // Record access count and timestamp
        access.RecordAccess(nowUtc);
        await _unitOfWork.SaveChangesAsync(ct);

        return await BuildSessionResponseAsync(
            tenantId.Value,
            access,
            reservation,
            resource,
            facility,
            venueProfile,
            nowUtc,
            ct
        );
    }
}
