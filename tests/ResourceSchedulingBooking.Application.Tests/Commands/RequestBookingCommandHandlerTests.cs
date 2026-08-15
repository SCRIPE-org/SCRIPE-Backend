using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Application.Commands;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Tests.Commands;

public sealed class RequestBookingCommandHandlerTests
{
    private readonly IReservationRepository _reservationRepository = Substitute.For<IReservationRepository>();
    private readonly IBookingRequestRepository _bookingRequestRepository = Substitute.For<IBookingRequestRepository>();
    private readonly IBookingStatusHistoryRepository _historyRepository = Substitute.For<IBookingStatusHistoryRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IResourceSchedulingBookingUnitOfWork _unitOfWork = Substitute.For<IResourceSchedulingBookingUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly RequestBookingCommandHandler _handler;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();

    public RequestBookingCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.HasPermission("booking-requests.create").Returns(true);
        _idEncryption.TryDecrypt("encrypted-reservation-id").Returns(_reservationId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-booking-request-id");
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");

        _handler = new RequestBookingCommandHandler(
            _reservationRepository, _bookingRequestRepository, _historyRepository, _idEncryption, _unitOfWork, _l, _currentUser);
    }

    private static RequestBookingCommand Command() => new("encrypted-reservation-id");

    private Reservation DraftReservation() => new()
    {
        Id = _reservationId,
        TenantId = _tenantId,
        Status = ReservationStatus.Draft,
        ReservationNumber = "RES-20260301-ABC123",
    };

    [Fact]
    public async Task Handle_ShouldTransitionToRequested_AndWriteBookingRequest_WhenDraft()
    {
        var reservation = DraftReservation();
        _reservationRepository.GetByIdAsync(_reservationId, Arg.Any<CancellationToken>()).Returns(reservation);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-booking-request-id");
        reservation.Status.Should().Be(ReservationStatus.Requested);
        await _bookingRequestRepository.Received(1).AddAsync(
            Arg.Is<BookingRequest>(r => r.ReservationId == _reservationId), Arg.Any<CancellationToken>());
        await _historyRepository.Received(1).AddAsync(
            Arg.Is<BookingStatusHistory>(h =>
                h.FromStatus == ReservationStatus.Draft && h.ToStatus == ReservationStatus.Requested && h.TransitionCode == "T02"),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenEffectiveTenantIdIsNull()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _bookingRequestRepository.DidNotReceive().AddAsync(Arg.Any<BookingRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenPermissionIsMissing()
    {
        _currentUser.HasPermission("booking-requests.create").Returns(false);
        _reservationRepository.GetByIdAsync(_reservationId, Arg.Any<CancellationToken>()).Returns(DraftReservation());

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _bookingRequestRepository.DidNotReceive().AddAsync(Arg.Any<BookingRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenReservationDoesNotExist()
    {
        _reservationRepository.GetByIdAsync(_reservationId, Arg.Any<CancellationToken>()).Returns((Reservation?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenReservationIsNotInDraft()
    {
        var reservation = DraftReservation();
        reservation.Status = ReservationStatus.Held;
        _reservationRepository.GetByIdAsync(_reservationId, Arg.Any<CancellationToken>()).Returns(reservation);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _bookingRequestRepository.DidNotReceive().AddAsync(Arg.Any<BookingRequest>(), Arg.Any<CancellationToken>());
    }
}
