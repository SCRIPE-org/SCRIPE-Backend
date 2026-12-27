using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

public sealed class GetReservationOperationalDetailQueryHandlerTests
{
    private readonly IReservationRepository _reservations =
        Substitute.For<IReservationRepository>();
    private readonly IBookingHoldRepository _holds = Substitute.For<IBookingHoldRepository>();
    private readonly IBookingStatusHistoryRepository _history =
        Substitute.For<IBookingStatusHistoryRepository>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly GetReservationOperationalDetailQueryHandler _handler;

    public GetReservationOperationalDetailQueryHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns("localized");
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");
        _clock.UtcNow.Returns(Utc(2026, 9, 10, 8));
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new(
            _reservations,
            _holds,
            _history,
            _ids,
            _clock,
            _localizer,
            _resources,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    [Fact]
    public void Query_RequiresVenueFeature() =>
        new GetReservationOperationalDetailQuery("reservation-1")
            .RequiredFeatureName.Should()
            .Be("Venue.Enabled");

    [Fact]
    public async Task Handle_ComposesLiveHoldAndChronologicalHistory()
    {
        var reservationId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var holdId = Guid.NewGuid();
        var reservation = Reservation(
            reservationId,
            resourceId,
            customerId,
            ReservationStatus.Held
        );
        reservation.PayerContactId = payerId;
        reservation.PriceSnapshotId = snapshotId;
        var hold = new BookingHold
        {
            Id = holdId,
            ReservationId = reservationId,
            Status = BookingHoldStatus.Active,
            ExpiresAtUtc = Utc(2026, 9, 10, 9),
            IdempotencyKey = "private-key",
        };
        var later = History(
            reservationId,
            "T04",
            ReservationStatus.Draft,
            ReservationStatus.Held,
            Utc(2026, 9, 10, 7)
        );
        var earlier = History(
            reservationId,
            "T01",
            null,
            ReservationStatus.Draft,
            Utc(2026, 9, 10, 6)
        );

        _ids.TryDecrypt("reservation-1").Returns(reservationId);
        _ids.Encrypt(reservationId).Returns("reservation-1");
        _ids.Encrypt(resourceId).Returns("resource-1");
        _ids.Encrypt(customerId).Returns("contact-1");
        _ids.Encrypt(payerId).Returns("payer-1");
        _ids.Encrypt(snapshotId).Returns("snapshot-1");
        _ids.Encrypt(holdId).Returns("hold-1");
        _reservations
            .GetByIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _holds
            .GetActiveByReservationIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns(hold);
        _history
            .GetByReservationIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns([later, earlier]);

        var result = await _handler.Handle(
            new GetReservationOperationalDetailQuery("reservation-1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveHold.Should().NotBeNull();
        result.Value.ActiveHold!.Id.Should().Be("hold-1");
        result.Value.History.Select(item => item.TransitionCode).Should().Equal("T01", "T04");
        result.Value.CustomerContactId.Should().Be("contact-1");
        result.Value.PayerContactId.Should().Be("payer-1");
        result.Value.PriceSnapshotId.Should().Be("snapshot-1");
        result.Value.ResourceId.Should().Be("resource-1");
    }

    [Fact]
    public async Task Handle_DoesNotPresentExpiredUnsweptHoldAsActive()
    {
        var reservationId = Guid.NewGuid();
        var reservation = Reservation(
            reservationId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ReservationStatus.Held
        );
        var expiredAtUtc = _clock.UtcNow;
        _ids.TryDecrypt("reservation-1").Returns(reservationId);
        _reservations
            .GetByIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _holds
            .GetActiveByReservationIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns(
                new BookingHold
                {
                    Id = Guid.NewGuid(),
                    ReservationId = reservationId,
                    Status = BookingHoldStatus.Active,
                    ExpiresAtUtc = expiredAtUtc,
                    IdempotencyKey = "private-key",
                }
            );

        var result = await _handler.Handle(
            new GetReservationOperationalDetailQuery("reservation-1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveHold.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ReturnsTheSameNotFoundShapeWithoutReadingSatellites()
    {
        var reservationId = Guid.NewGuid();
        _ids.TryDecrypt("reservation-1").Returns(reservationId);
        _reservations
            .GetByIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns((Reservation?)null);

        var result = await _handler.Handle(
            new GetReservationOperationalDetailQuery("reservation-1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _holds.DidNotReceiveWithAnyArgs().GetActiveByReservationIdAsync(default, default);
        await _history.DidNotReceiveWithAnyArgs().GetByReservationIdAsync(default, default);
    }

    private static Reservation Reservation(
        Guid id,
        Guid resourceId,
        Guid customerId,
        ReservationStatus status
    )
    {
        var reservation = new Reservation
        {
            Id = id,
            ReservationNumber = "RES-1",
            ResourceId = resourceId,
            RequestedStartUtc = Utc(2026, 9, 10, 10),
            RequestedEndUtc = Utc(2026, 9, 10, 11),
            Quantity = 2,
            CustomerContactId = customerId,
            BookerContactId = customerId,
            PayerContactId = customerId,
        };
        if (status == ReservationStatus.Held)
            reservation.TransitionTo(ReservationStatus.Held);
        return reservation;
    }

    private static BookingStatusHistory History(
        Guid reservationId,
        string code,
        ReservationStatus? from,
        ReservationStatus to,
        DateTime at
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            TransitionCode = code,
            FromStatus = from,
            ToStatus = to,
            CreatedAt = at,
            CorrelationId = Guid.NewGuid(),
        };

    private static DateTime Utc(int year, int month, int day, int hour) =>
        new(year, month, day, hour, 0, 0, DateTimeKind.Utc);
}
