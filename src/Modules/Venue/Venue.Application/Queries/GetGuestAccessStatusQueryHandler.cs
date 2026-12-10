using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handles <see cref="GetGuestAccessStatusQuery"/> requests to retrieve guest pass and QR token issuance metadata.
/// </summary>
public sealed class GetGuestAccessStatusQueryHandler
    : IRequestHandler<GetGuestAccessStatusQuery, Result<GuestAccessStatusResponse>>
{
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly VenueOperationalScopeGuard _scopeGuard;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>Initializes a new instance of the <see cref="GetGuestAccessStatusQueryHandler"/>.</summary>
    public GetGuestAccessStatusQueryHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        VenueOperationalScopeGuard scopeGuard,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _scopeGuard = scopeGuard;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>Retrieves the active guest access link status for the specified reservation.</summary>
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
