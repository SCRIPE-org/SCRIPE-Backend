using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

public sealed class GetOperationsCalendarQueryHandlerTests
{
    private readonly IReservationRepository _reservations =
        Substitute.For<IReservationRepository>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly GetOperationsCalendarQueryHandler _handler;

    public GetOperationsCalendarQueryHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        _clock.UtcNow.Returns(new DateTime(2026, 3, 8, 3, 0, 0, DateTimeKind.Utc));
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource { Name = "Court 1" });
        _handler = new GetOperationsCalendarQueryHandler(
            _reservations,
            _ids,
            _currentUser,
            _clock,
            _localizer,
            _resources,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    [Fact]
    public void Query_RequiresVenueFeature()
    {
        var query = new GetOperationsCalendarQuery(new DateOnly(2026, 9, 2), "UTC", ["resource-1"]);

        query.RequiredFeatureName.Should().Be("Venue.Enabled");
    }

    [Fact]
    public async Task Handle_RejectsAnUnboundedResourceSet()
    {
        var empty = await _handler.Handle(
            new GetOperationsCalendarQuery(new DateOnly(2026, 9, 2), "UTC", []),
            CancellationToken.None
        );
        var excessive = await _handler.Handle(
            new GetOperationsCalendarQuery(
                new DateOnly(2026, 9, 2),
                "UTC",
                Enumerable.Range(1, 51).Select(index => $"resource-{index}").ToArray()
            ),
            CancellationToken.None
        );

        empty.IsSuccess.Should().BeFalse();
        excessive.IsSuccess.Should().BeFalse();
        await _reservations
            .DidNotReceiveWithAnyArgs()
            .GetOperationsCalendarAllocationsAsync(
                default!,
                default,
                default,
                default,
                default,
                default
            );
    }

    [Fact]
    public async Task Handle_RejectsAnInvalidEncryptedResourceId()
    {
        _ids.TryDecrypt("invalid").Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetOperationsCalendarQuery(new DateOnly(2026, 9, 2), "UTC", ["invalid"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _reservations
            .DidNotReceiveWithAnyArgs()
            .GetOperationsCalendarAllocationsAsync(
                default!,
                default,
                default,
                default,
                default,
                default
            );
    }

    [Fact]
    public async Task Handle_UsesTheTimezoneKernelForADstDay_AndMapsTheBoundedProjection()
    {
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var reservation = new Reservation
        {
            Id = reservationId,
            TenantId = _currentUser.EffectiveTenantId,
            ReservationNumber = "RES-1",
            ResourceId = resourceId,
            RequestedStartUtc = new DateTime(2026, 3, 8, 6, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 3, 8, 7, 0, 0, DateTimeKind.Utc),
            Quantity = 1,
            CustomerContactId = customerId,
            BookerContactId = customerId,
            PayerContactId = customerId,
        };
        reservation.TransitionTo(ReservationStatus.Held);

        _ids.TryDecrypt("resource-1").Returns(resourceId);
        _ids.Encrypt(resourceId).Returns("resource-1");
        _ids.Encrypt(reservationId).Returns("reservation-1");
        _ids.Encrypt(customerId).Returns("customer-1");
        _reservations
            .GetOperationsCalendarAllocationsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids.Count == 1 && ids.First() == resourceId
                ),
                new DateTime(2026, 3, 8, 5, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 3, 9, 4, 0, 0, DateTimeKind.Utc),
                _clock.UtcNow,
                500,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new OperationsCalendarAllocationPage(
                    [
                        new OperationsCalendarAllocation(
                            reservation,
                            new DateTime(2026, 3, 8, 8, 0, 0, DateTimeKind.Utc)
                        ),
                    ],
                    false
                )
            );

        var result = await _handler.Handle(
            new GetOperationsCalendarQuery(
                new DateOnly(2026, 3, 8),
                "America/New_York",
                ["resource-1"]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.FromUtc.Should().Be(new DateTime(2026, 3, 8, 5, 0, 0, DateTimeKind.Utc));
        result.Value.ToUtc.Should().Be(new DateTime(2026, 3, 9, 4, 0, 0, DateTimeKind.Utc));
        result.Value.ToUtc.Subtract(result.Value.FromUtc).Should().Be(TimeSpan.FromHours(23));
        result
            .Value.Blocks.Should()
            .ContainSingle(block =>
                block.ReservationId == "reservation-1"
                && block.ResourceId == "resource-1"
                && block.CustomerContactId == "customer-1"
                && block.Status == ReservationStatus.Held
                && block.HoldExpiresAtUtc.HasValue
            );
    }

    [Fact]
    public async Task Handle_UsesFirstValidCairoInstant_WhenDstStartsAtLocalMidnight()
    {
        var resourceId = Guid.NewGuid();
        _ids.TryDecrypt("resource-1").Returns(resourceId);
        _reservations
            .GetOperationsCalendarAllocationsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == resourceId),
                new DateTime(2026, 4, 23, 22, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 4, 24, 21, 0, 0, DateTimeKind.Utc),
                _clock.UtcNow,
                500,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OperationsCalendarAllocationPage([], false));

        var result = await _handler.Handle(
            new GetOperationsCalendarQuery(
                new DateOnly(2026, 4, 24),
                "Africa/Cairo",
                ["resource-1"]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.FromUtc.Should().Be(new DateTime(2026, 4, 23, 22, 0, 0, DateTimeKind.Utc));
        result.Value.ToUtc.Should().Be(new DateTime(2026, 4, 24, 21, 0, 0, DateTimeKind.Utc));
        result.Value.ToUtc.Subtract(result.Value.FromUtc).Should().Be(TimeSpan.FromHours(23));
    }
}
