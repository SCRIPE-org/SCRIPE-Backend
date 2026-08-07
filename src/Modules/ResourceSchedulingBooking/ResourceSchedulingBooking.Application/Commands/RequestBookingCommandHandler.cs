using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Commands;

/// <summary>
/// Handler for RequestBookingCommand (T02). Re-checks the Reservation is still in
/// <c>Draft</c> at the trusted write boundary (never trusts a client's stale view), transitions it
/// to <c>Requested</c>, and writes the <see cref="BookingRequest"/> satellite row.
/// </summary>
public sealed class RequestBookingCommandHandler : IRequestHandler<RequestBookingCommand, Result<string>>
{
    private const string CreatePermission = "booking-requests.create";

    private readonly IReservationRepository _reservationRepository;
    private readonly IBookingRequestRepository _bookingRequestRepository;
    private readonly IBookingStatusHistoryRepository _historyRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IResourceSchedulingBookingUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public RequestBookingCommandHandler(
        IReservationRepository reservationRepository,
        IBookingRequestRepository bookingRequestRepository,
        IBookingStatusHistoryRepository historyRepository,
        IIdEncryptionService idEncryption,
        IResourceSchedulingBookingUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _reservationRepository = reservationRepository;
        _bookingRequestRepository = bookingRequestRepository;
        _historyRepository = historyRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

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
            return Error.Validation(ErrorCodes.InvalidFormat, _l["entity.invalidId", new { entity = _l.Entity("reservation") }]);
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation == null || reservation.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        if (reservation.Status != ReservationStatus.Draft)
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.notInDraft"]);
        }

        var bookingRequest = new BookingRequest
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ReservationId = reservation.Id,
        };
        await _bookingRequestRepository.AddAsync(bookingRequest, ct);

        reservation.Status = ReservationStatus.Requested;

        await _historyRepository.AddAsync(new BookingStatusHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ReservationId = reservation.Id,
            FromStatus = ReservationStatus.Draft,
            ToStatus = ReservationStatus.Requested,
            TransitionCode = "T02",
            ActorId = _currentUser.Id,
            CorrelationId = Guid.NewGuid(),
        }, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(bookingRequest.Id);
    }
}
