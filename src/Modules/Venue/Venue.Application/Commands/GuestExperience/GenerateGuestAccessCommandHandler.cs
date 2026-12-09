using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Generates or regenerates a short-lived guest reservation access credential and fragment URL.
/// </summary>
public sealed class GenerateGuestAccessCommandHandler
    : IRequestHandler<GenerateGuestAccessCommand, Result<GenerateGuestAccessResponse>>
{
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IFacilityResourceProfileReader _profileReader;
    private readonly IFacilityRepository _facilityRepository;
    private readonly IVenueProfileRepository _venueProfileRepository;
    private readonly IFeatureChecker _featureChecker;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IConfiguration _configuration;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly VenueOperationalScopeGuard _scopeGuard;
    private readonly ILogger<GenerateGuestAccessCommandHandler> _logger;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="GenerateGuestAccessCommandHandler"/> class.
    /// </summary>
    public GenerateGuestAccessCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IFeatureChecker featureChecker,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IConfiguration configuration,
        IVenueUnitOfWork unitOfWork,
        VenueOperationalScopeGuard scopeGuard,
        ILogger<GenerateGuestAccessCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _profileReader = profileReader;
        _facilityRepository = facilityRepository;
        _venueProfileRepository = venueProfileRepository;
        _featureChecker = featureChecker;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _configuration = configuration;
        _unitOfWork = unitOfWork;
        _scopeGuard = scopeGuard;
        _logger = logger;
        _l = localizer;
    }

    /// <summary>
    /// Rotates any previous guest credential for the reservation and issues a new cryptographically random fragment access link.
    /// </summary>
    /// <param name="request">Command specifying the encrypted target reservation identifier.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Generated guest access URL and expiration timestamp, or an error result.</returns>
    public async Task<Result<GenerateGuestAccessResponse>> Handle(
        GenerateGuestAccessCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                _l["auth.tenantContextRequired"]
            );
        }

        var isFeatureEnabled = await _featureChecker.IsEnabledAsync(
            tenantId.Value,
            "Venue.GuestExperience.Enabled",
            ct
        );
        if (!isFeatureEnabled)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["guest.featureNotLicensed"]);
        }

        var reservationId = _idEncryption.TryDecrypt(request.EncryptedReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.TenantId != tenantId.Value || reservation.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || resource.TenantId != tenantId.Value
            || !(await _scopeGuard.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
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

        if (venueProfile is null || !venueProfile.EnableGuestExperience)
        {
            return Error.Validation(ErrorCodes.Forbidden, _l["guest.channelDisabledForVenue"]);
        }

        var nowUtc = DateTime.UtcNow;

        // Revoke any existing active access credential
        var existingActive = await _accessRepository.GetActiveByReservationIdAsync(
            tenantId.Value,
            reservation.Id,
            ct
        );
        if (existingActive is not null)
        {
            existingActive.Revoke("Regenerated by operator", nowUtc);
        }

        // Generate 32 bytes cryptographically secure random token (256 bits entropy)
        var rawBytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = Convert
            .ToBase64String(rawBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

        // Secure system TTL policy: link remains valid through reservation end + 24 hours grace.
        // For past bookings, grant 24 hours review window. Max safety cap is 365 days.
        var baselineExpiry = reservation.RequestedEndUtc.AddHours(24);
        var expiresAtUtc = baselineExpiry > nowUtc ? baselineExpiry : nowUtc.AddHours(24);
        if (expiresAtUtc > nowUtc.AddDays(365))
        {
            expiresAtUtc = nowUtc.AddDays(365);
        }

        var canGrantCancel =
            _currentUser.HasPermission("reservations.cancel")
            || _currentUser.HasPermissionForTenant("reservations.cancel", tenantId.Value);
        var allowedActions = canGrantCancel ? "View,Cancel" : "View";

        var access = new GuestReservationAccess
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ReservationId = reservation.Id,
            TokenHash = tokenHash,
            ExpiresAtUtc = expiresAtUtc,
            AllowedActions = allowedActions,
        };

        await _accessRepository.AddAsync(access, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Guest access link generated for ReservationId {ReservationId}, TenantId {TenantId} (GuestAccessId {GuestAccessId}).",
            reservation.Id,
            tenantId.Value,
            access.Id
        );

        var clientBaseUrl = _configuration["App:ClientUrl"] ?? "http://localhost:3000";
        // Fragment URL ensures token is NEVER sent in HTTP request path or logged by proxies (Correction 1)
        var link = $"{clientBaseUrl.TrimEnd('/')}/bookings/guest#{rawToken}";

        return Result.Success(new GenerateGuestAccessResponse(link, expiresAtUtc));
    }
}
