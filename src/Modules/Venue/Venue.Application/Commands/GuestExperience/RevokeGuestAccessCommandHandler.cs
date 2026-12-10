using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Revokes an active guest reservation access link for the specified reservation.
/// </summary>
public sealed class RevokeGuestAccessCommandHandler
    : IRequestHandler<RevokeGuestAccessCommand, Result<bool>>
{
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly VenueOperationalScopeGuard _scopeGuard;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILogger<RevokeGuestAccessCommandHandler> _logger;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeGuestAccessCommandHandler"/> class.
    /// </summary>
    public RevokeGuestAccessCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        VenueOperationalScopeGuard scopeGuard,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILogger<RevokeGuestAccessCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _scopeGuard = scopeGuard;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _l = localizer;
    }

    /// <summary>
    /// Revokes the active guest credential for the reservation if one exists.
    /// </summary>
    /// <param name="request">Command identifying the reservation and optional revocation reason.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns><c>true</c> on success or when no active access exists; otherwise an error result.</returns>
    public async Task<Result<bool>> Handle(RevokeGuestAccessCommand request, CancellationToken ct)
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
            reservationId.Value,
            ct
        );
        if (activeAccess is null)
        {
            return Result.Success(true);
        }

        activeAccess.Revoke(request.Reason ?? "Revoked by operator", DateTime.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Guest access revoked for ReservationId {ReservationId} (GuestAccessId {GuestAccessId}).",
            reservationId.Value,
            activeAccess.Id
        );

        return Result.Success(true);
    }
}
