using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

public sealed class RequestBookingCommandHandlerTests
{
    private readonly IReservationRepository _reservationRepository =
        Substitute.For<IReservationRepository>();
    private readonly IBookingRequestRepository _bookingRequestRepository =
        Substitute.For<IBookingRequestRepository>();
    private readonly IBookingStatusHistoryRepository _historyRepository =
        Substitute.For<IBookingStatusHistoryRepository>();
    private readonly ISchedulableResourceRepository _resourceRepository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly RequestBookingCommandHandler _handler;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();

    public RequestBookingCommandHandlerTests()
    {
        _unitOfWork.ConfigureExecuteInTransaction<Result<string>>();
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.HasPermission("booking-requests.create").Returns(true);
        _idEncryption.TryDecrypt("encrypted-reservation-id").Returns(_reservationId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-booking-request-id");
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Draft,
                ReservationStatus.Requested,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    Name = "Court 1",
                }
            );

        _handler = new RequestBookingCommandHandler(
            _reservationRepository,
            _bookingRequestRepository,
            _historyRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _resourceRepository,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static RequestBookingCommand Command() => new("encrypted-reservation-id");

    private Reservation DraftReservation() =>
        new()
        {
            Id = _reservationId,
            TenantId = _tenantId,
            ResourceId = _resourceId,
            ReservationNumber = "RES-20260301-ABC123",
        };

    [Fact]
    public async Task Handle_ShouldTransitionToRequested_AndWriteBookingRequest_WhenDraft()
    {
        var reservation = DraftReservation();
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-booking-request-id");
        reservation.Status.Should().Be(ReservationStatus.Requested);
        await _bookingRequestRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingRequest>(r => r.ReservationId == _reservationId),
                Arg.Any<CancellationToken>()
            );
        await _historyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingStatusHistory>(h =>
                    h.FromStatus == ReservationStatus.Draft
                    && h.ToStatus == ReservationStatus.Requested
                    && h.TransitionCode == "T02"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).BeginTransactionAsync(Arg.Any<CancellationToken>());
        await _reservationRepository
            .Received(1)
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Draft,
                ReservationStatus.Requested,
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenEffectiveTenantIdIsNull()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _bookingRequestRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenPermissionIsMissing()
    {
        _currentUser.HasPermission("booking-requests.create").Returns(false);
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(DraftReservation());

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _bookingRequestRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenReservationDoesNotExist()
    {
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns((Reservation?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenReservationIsNotInDraft()
    {
        var reservation = DraftReservation();
        reservation.TransitionTo(ReservationStatus.Held); // T04 — past Draft, so T02 is no longer legal
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _bookingRequestRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingRequest>(), Arg.Any<CancellationToken>());
        await _reservationRepository
            .DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldReturnConflictWithoutSideEffects_WhenConcurrentRequestWinsTransition()
    {
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(DraftReservation());
        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Draft,
                ReservationStatus.Requested,
                Arg.Any<CancellationToken>()
            )
            .Returns(0);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _bookingRequestRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingRequest>(), Arg.Any<CancellationToken>());
        await _historyRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConcurrentAttempts_ExactlyOneSucceedsAndWritesT02SideEffects()
    {
        var casWinnerChosen = 0;
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(_ => DraftReservation());
        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Draft,
                ReservationStatus.Requested,
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => Interlocked.CompareExchange(ref casWinnerChosen, 1, 0) == 0 ? 1 : 0);

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<Result<string>> AttemptAsync()
        {
            await start.Task;
            return await _handler.Handle(Command(), CancellationToken.None);
        }

        var attempts = new[] { AttemptAsync(), AttemptAsync() };
        start.SetResult();
        var results = await Task.WhenAll(attempts);

        results.Count(r => r.IsSuccess).Should().Be(1);
        results
            .Count(r => !r.IsSuccess && r.Error.Code == ErrorCodes.OperationConflict)
            .Should()
            .Be(1);
        await _bookingRequestRepository
            .Received(1)
            .AddAsync(Arg.Any<BookingRequest>(), Arg.Any<CancellationToken>());
        await _historyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingStatusHistory>(h => h.TransitionCode == "T02"),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RepeatedAfterSuccess_ReturnsConflictWithoutDuplicatingSideEffects()
    {
        var reservation = DraftReservation();
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        var first = await _handler.Handle(Command(), CancellationToken.None);
        var replay = await _handler.Handle(Command(), CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        replay.IsSuccess.Should().BeFalse();
        replay.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _bookingRequestRepository
            .Received(1)
            .AddAsync(Arg.Any<BookingRequest>(), Arg.Any<CancellationToken>());
        await _historyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingStatusHistory>(h => h.TransitionCode == "T02"),
                Arg.Any<CancellationToken>()
            );
    }
}
