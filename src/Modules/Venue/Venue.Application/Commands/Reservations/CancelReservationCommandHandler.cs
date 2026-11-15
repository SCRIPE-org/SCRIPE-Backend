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
/// T13 ordinary cancellation handler. CheckedIn cancellation is T17 and deliberately has no path
/// through this handler.
/// </summary>
public sealed partial class CancelReservationCommandHandler
    : ReservationLifecycleActionCommandHandlerBase,
        IRequestHandler<CancelReservationCommand, Result<ReservationLifecycleActionResult>>
{
    private const string OperationName = "ResourceSchedulingBooking.CancelReservation";
    private const string Permission = "reservations.cancel";
    private const int MaximumReasonLength = 1000;
    private const int IdempotencyFingerprintVersion = 1;
    private readonly IBookingHoldRepository _holds;
    private readonly IQuotaCounterService _quota;
    private readonly ILogger<CancelReservationCommandHandler> _typedLogger;

    /// <summary>
    /// Initializes a new instance of the <see cref="CancelReservationCommandHandler"/> class.
    /// </summary>
    public CancelReservationCommandHandler(
        IReservationRepository reservations,
        IBookingIdempotencyRecordRepository idempotency,
        IBookingStatusHistoryRepository history,
        ICapacityLedgerEntryRepository ledger,
        IResourceCapacityBucketRepository buckets,
        IBookingHoldRepository holds,
        IQuotaCounterService quota,
        IIdEncryptionService ids,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<CancelReservationCommandHandler> logger,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope
    )
        : base(
            reservations,
            idempotency,
            history,
            ledger,
            buckets,
            ids,
            unitOfWork,
            localizer,
            currentUser,
            logger,
            resources,
            scope
        )
    {
        _holds = holds;
        _quota = quota;
        _typedLogger = logger;
    }

    /// <summary>
    /// Cancels an eligible reservation before arrival, releasing active holds, capacity, and quota where applicable.
    /// </summary>
    /// <param name="request">Cancellation command payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Updated reservation lifecycle result on success or replay; otherwise an error result.</returns>
    public async Task<Result<ReservationLifecycleActionResult>> Handle(
        CancelReservationCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        if (!_currentUser.HasPermission(Permission))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["booking.changeOperationPermissionDenied"]
            );

        var keyResult = IdempotencyKey.Create(
            tenantId.Value,
            OperationName,
            request.IdempotencyKey
        );
        if (!keyResult.IsSuccess)
            return Result.Failure<ReservationLifecycleActionResult>(keyResult.Error);

        var reason = request.Reason?.Trim();
        var reservationId = _idEncryption.TryDecrypt(request.ReservationId);
        if (!reservationId.HasValue)
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.IsDeleted || reservation.TenantId != tenantId.Value)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));

        var requestFingerprint = CreateCancellationFingerprint(reservationId.Value, reason);
        var existing = await _idempotencyRepository.GetAsync(
            OperationName,
            request.IdempotencyKey,
            ct
        );
        if (existing is not null)
        {
            return ReplayCancellation(existing, reservationId.Value, requestFingerprint);
        }

        if (string.IsNullOrWhiteSpace(reason))
            return Error.Validation(ErrorCodes.Required, _l["booking.cancellationReasonRequired"]);
        if (reason.Length > MaximumReasonLength)
            return Error.Validation(ErrorCodes.MaxLength, _l["booking.cancellationReasonTooLong"]);

        var source = reservation.Status;
        var ordinarySource =
            source
            is ReservationStatus.Draft
                or ReservationStatus.Requested
                or ReservationStatus.Held
                or ReservationStatus.PendingApproval
                or ReservationStatus.Confirmed;
        if (!ordinarySource || !reservation.CanTransitionTo(ReservationStatus.Cancelled))
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.notEligibleForCancellation"]
            );

        BookingHold? activeHold = null;
        if (source == ReservationStatus.Held)
        {
            activeHold = await _holds.GetActiveByReservationIdAsync(reservation.Id, ct);
            if (activeHold is null)
                return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.noActiveHold"]);
        }

        return await ExecuteCancellationTransactionAsync(
            tenantId.Value,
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
