using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.DTOs;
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
    private readonly IPartyReader _partyReader;
    private readonly IFinanceReservationSummaryReader _financeReader;
    private readonly ILogger<GetGuestReservationViewQueryHandler> _logger;
    private readonly ILocalizer _l;

    public GetGuestReservationViewQueryHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IPartyReader partyReader,
        IFinanceReservationSummaryReader financeReader,
        ILogger<GetGuestReservationViewQueryHandler> logger,
        ILocalizer localizer
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _profileReader = profileReader;
        _facilityRepository = facilityRepository;
        _venueProfileRepository = venueProfileRepository;
        _partyReader = partyReader;
        _financeReader = financeReader;
        _logger = logger;
        _l = localizer;
    }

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

        // Fetch customer name
        var partyResult = await _partyReader.GetByIdAsync(
            session.TenantId,
            reservation.CustomerPartyId,
            ct
        );
        var customerName = partyResult.IsSuccess ? partyResult.Value.DisplayName : null;

        // Fetch finance summary
        var financeResult = await _financeReader.GetSummaryByReservationIdAsync(
            session.TenantId,
            reservation.Id,
            ct
        );
        GuestFinancialSummaryResponse? financialSummary = null;
        if (financeResult.IsSuccess && financeResult.Value is not null)
        {
            var f = financeResult.Value;
            financialSummary = new GuestFinancialSummaryResponse(
                f.InvoiceNumber,
                f.CurrencyCode,
                f.TotalAmount,
                f.PaidAmount,
                f.OutstandingAmount,
                f.Status
            );
        }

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

/// <summary>
/// Handles <see cref="GetGuestAccessStatusQuery"/> requests to retrieve guest pass and QR token issuance metadata.
/// </summary>
public sealed class GetGuestAccessStatusQueryHandler
    : IRequestHandler<GetGuestAccessStatusQuery, Result<GuestAccessStatusResponse>>
{
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetGuestAccessStatusQueryHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<GuestAccessStatusResponse>> Handle(
        GetGuestAccessStatusQuery request,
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

        var activeAccess = await _accessRepository.GetActiveByReservationIdAsync(
            tenantId.Value,
            reservation.Id,
            ct
        );
        if (activeAccess is null)
        {
            return Result.Success(
                new GuestAccessStatusResponse(
                    HasActiveLink: false,
                    ExpiresAtUtc: null,
                    LastAccessedAtUtc: null,
                    AccessCount: 0,
                    IsRevoked: false
                )
            );
        }

        return Result.Success(
            new GuestAccessStatusResponse(
                HasActiveLink: true,
                ExpiresAtUtc: activeAccess.ExpiresAtUtc,
                LastAccessedAtUtc: activeAccess.LastAccessedAtUtc,
                AccessCount: activeAccess.AccessCount,
                IsRevoked: activeAccess.IsRevoked
            )
        );
    }
}
