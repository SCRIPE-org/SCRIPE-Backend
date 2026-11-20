using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Handler for RequestBookingCommand (T02). Re-checks the Reservation is still in
/// <c>Draft</c> at the trusted write boundary (never trusts a client's stale view), transitions it
/// to <c>Requested</c>, and writes the <see cref="BookingRequest"/> satellite row.
/// </summary>
public sealed class RequestBookingCommandHandler
    : IRequestHandler<RequestBookingCommand, Result<string>>
{
    private const string CreatePermission = "booking-requests.create";

    private readonly IReservationRepository _reservationRepository;
    private readonly IBookingRequestRepository _bookingRequestRepository;
    private readonly IBookingStatusHistoryRepository _historyRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ISchedulableResourceRepository _resources;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of <see cref="RequestBookingCommandHandler"/>.
    /// </summary>
    public RequestBookingCommandHandler(
        IReservationRepository reservationRepository,
        IBookingRequestRepository bookingRequestRepository,
        IBookingStatusHistoryRepository historyRepository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope
    )
    {
        _reservationRepository = reservationRepository;
        _bookingRequestRepository = bookingRequestRepository;
        _historyRepository = historyRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _resources = resources;
        _scope = scope;
    }

    /// <summary>
    /// Transitions a draft reservation to Requested and persists the associated booking request record.
    /// </summary>
    public async Task<Result<string>> Handle(RequestBookingCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (!_currentUser.HasPermission(CreatePermission))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["booking.permissionDenied"]);
        }

        var reservationId = _idEncryption.TryDecrypt(request.ReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation == null || reservation.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resources.GetByIdAsync(reservation.ResourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));

        // VEN-05: ask the lifecycle matrix rather than hardcoding "must be Draft". Equivalent today
        // — Draft is the only state with an edge to Requested — but it stays correct on its own if
        // D-01 ever grants another state that edge, instead of silently disagreeing with the matrix.
        if (!reservation.CanTransitionTo(ReservationStatus.Requested))
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.notInDraft"]);
        }

        var fromStatus = reservation.Status;

        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            // VEN-05B linearization point. The earlier domain check establishes that the edge is
            // legal; the status predicate establishes that this request, rather than a concurrent
            // lifecycle command, won the right to persist it.
            var transitioned = await _reservationRepository.TryTransitionStatusAsync(
                reservation.Id,
                fromStatus,
                ReservationStatus.Requested,
                ct
            );

            if (transitioned == 0)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.notInDraft"]);
            }

            // ExecuteUpdate bypasses the change tracker. Keep the live aggregate aligned through
            // the same domain lifecycle authority used by every other transition.
            reservation.TransitionTo(ReservationStatus.Requested);

            var bookingRequest = new BookingRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ReservationId = reservation.Id,
            };
            await _bookingRequestRepository.AddAsync(bookingRequest, ct);

            await _historyRepository.AddAsync(
                new BookingStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    ReservationId = reservation.Id,
                    FromStatus = fromStatus,
                    ToStatus = ReservationStatus.Requested,
                    TransitionCode = "T02",
                    ActorId = _currentUser.Id,
                    ActorType = "Staff",
                    CorrelationId = Guid.NewGuid(),
                },
                ct
            );

            // Flushes the request, T02 history and tracked aggregate state atomically with the CAS.
            await _unitOfWork.CommitTransactionAsync(ct);

            return _idEncryption.Encrypt(bookingRequest.Id);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }
}
