using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Explicitly confirms external settlement for an <see cref="CommercialSettlementMode.ExternalSettlement"/>
/// reservation, enforcing operational scope, durable idempotency, and outbox event emission.
/// </summary>
public sealed class ConfirmReservationExternalSettlementCommandHandler
    : IRequestHandler<ConfirmReservationExternalSettlementCommand, Result<ReservationResponse>>
{
    private const string OperationName = "ResourceSchedulingBooking.ConfirmExternalSettlement";
    private const string ConfirmPermission = "reservations.confirm";
    private const int IdempotencyFingerprintVersion = 1;

    private readonly IReservationRepository _reservations;
    private readonly ISchedulableResourceRepository _resources;
    private readonly IBookingIdempotencyRecordRepository _idempotency;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _ids;
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly IFacilityResourceProfileReader? _profiles;
    private readonly ILogger<ConfirmReservationExternalSettlementCommandHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="ConfirmReservationExternalSettlementCommandHandler"/>.</summary>
    [ActivatorUtilitiesConstructor]
    public ConfirmReservationExternalSettlementCommandHandler(
        IReservationRepository reservations,
        ISchedulableResourceRepository resources,
        IBookingIdempotencyRecordRepository idempotency,
        IVenueUnitOfWork unitOfWork,
        IIdEncryptionService ids,
        SecureIdMapper secureIds,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        VenueOperationalScopeGuard scope,
        ILogger<ConfirmReservationExternalSettlementCommandHandler> logger,
        IFacilityResourceProfileReader? profiles = null
    )
    {
        _reservations = reservations;
        _resources = resources;
        _idempotency = idempotency;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _secureIds = secureIds;
        _l = localizer;
        _currentUser = currentUser;
        _clock = clock;
        _scope = scope;
        _logger = logger;
        _profiles = profiles;
    }

    /// <summary>Confirms external settlement on a reservation settled outside native Finance.</summary>
    public async Task<Result<ReservationResponse>> Handle(
        ConfirmReservationExternalSettlementCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || _currentUser.Id is not Guid actorId || actorId == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (!_currentUser.HasPermission(ConfirmPermission))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["booking.permissionDenied"]);
        }

        var trimmedRef = string.IsNullOrWhiteSpace(request.ExternalSettlementReference)
            ? null
            : request.ExternalSettlementReference.Trim();
        if (trimmedRef is null || trimmedRef.Length > 200)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["booking.externalSettlementReferenceInvalid"]
            );
        }

        var reservationId = _ids.TryDecrypt(request.ReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var hasIdempotencyKey = !string.IsNullOrWhiteSpace(request.IdempotencyKey);
        if (hasIdempotencyKey)
        {
            var keyValidation = IdempotencyKey.Create(
                tenantId.Value,
                OperationName,
                request.IdempotencyKey!
            );
            if (!keyValidation.IsSuccess)
            {
                return Result.Failure<ReservationResponse>(keyValidation.Error);
            }
        }

        var reservation = await _reservations.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.IsDeleted || reservation.TenantId != tenantId.Value)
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

        var fingerprint = ComputeFingerprint(reservationId.Value, trimmedRef, request.Notes);
        if (hasIdempotencyKey)
        {
            var existing = await _idempotency.GetAsync(OperationName, request.IdempotencyKey!, ct);
            if (existing is not null)
            {
                return Replay(existing, fingerprint);
            }
        }

        if (
            reservation.Status
            is not (
                ReservationStatus.Confirmed
                or ReservationStatus.CheckedIn
                or ReservationStatus.Completed
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.notEligibleForConfirmation"]
            );
        }

        if (reservation.SettlementMode != CommercialSettlementMode.ExternalSettlement)
        {
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.externalSettlementInvalidMode"]
            );
        }

        if (reservation.ExternalSettlementStatus == ExternalSettlementStatus.ExternallyConfirmed)
        {
            return string.Equals(
                reservation.ExternalSettlementReference,
                trimmedRef,
                StringComparison.Ordinal
            )
                ? Result.Success(reservation.ToResponse(_secureIds))
                : Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.externalSettlementConflict"]
                );
        }

        Guid? siteId = null;
        if (_profiles is not null && resource.FacilityResourceProfileId != Guid.Empty)
        {
            var profile = await _profiles.GetByIdAsync(
                tenantId.Value,
                resource.FacilityResourceProfileId,
                ct
            );
            if (profile.IsSuccess && profile.Value.SiteId != Guid.Empty)
            {
                siteId = profile.Value.SiteId;
            }
        }

        return await _unitOfWork.ExecuteInTransactionAsync<Result<ReservationResponse>>(
            async token =>
            {
                reservation.ConfirmExternalSettlement(
                    trimmedRef,
                    actorId,
                    _clock.UtcNow,
                    branchId: null,
                    siteId: siteId
                );
                _reservations.Update(reservation);

                var response = reservation.ToResponse(_secureIds);
                var result = Result.Success(response);

                if (hasIdempotencyKey)
                {
                    var receipt = new ExternalSettlementReceipt(
                        IdempotencyFingerprintVersion,
                        fingerprint,
                        response
                    );
                    await _idempotency.AddAsync(
                        BookingIdempotencyRecordMapper.ToRecord(
                            tenantId.Value,
                            OperationName,
                            request.IdempotencyKey!,
                            Result.Success(receipt)
                        ),
                        token
                    );
                }

                _logger.LogInformation(
                    "Confirmed external settlement for reservation {ReservationId} in tenant {TenantId} with ref {ExternalReference}.",
                    reservation.Id,
                    tenantId.Value,
                    trimmedRef
                );

                return result;
            },
            ct
        );
    }

    private Result<ReservationResponse> Replay(BookingIdempotencyRecord record, string fingerprint)
    {
        var receipt = BookingIdempotencyRecordMapper.Deserialize<ExternalSettlementReceipt>(record);
        if (!receipt.IsSuccess)
        {
            return Result.Failure<ReservationResponse>(receipt.Error);
        }

        if (
            receipt.Value.FingerprintVersion != IdempotencyFingerprintVersion
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(receipt.Value.RequestFingerprint),
                Encoding.ASCII.GetBytes(fingerprint)
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.idempotencyKeyPayloadConflict"]
            );
        }

        return Result.Replay(receipt.Value.Response);
    }

    private static string ComputeFingerprint(Guid reservationId, string reference, string? notes)
    {
        var canonical =
            $"ext-settle-v{IdempotencyFingerprintVersion}\n{reservationId:N}\n{reference}\n{notes?.Trim() ?? "-"}";
        return Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))
            .ToLowerInvariant();
    }

    private sealed record ExternalSettlementReceipt(
        int FingerprintVersion,
        string RequestFingerprint,
        ReservationResponse Response
    );
}
