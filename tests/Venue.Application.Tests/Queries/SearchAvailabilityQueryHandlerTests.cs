using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Queries;
using Venue.Domain.Availability;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

public sealed class SearchAvailabilityQueryHandlerTests
{
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IAvailabilityCalendarRepository _calendars =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly IReservationRepository _reservations =
        Substitute.For<IReservationRepository>();
    private readonly IAvailabilityDecisionResolver _resolver =
        Substitute.For<IAvailabilityDecisionResolver>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly SearchAvailabilityQueryHandler _handler;

    public SearchAvailabilityQueryHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        _ids.TryDecrypt("resource-id").Returns(_resourceId);
        _resources
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    Name = "Court 1",
                    PublicationStatus = PublicationStatus.Published,
                    Capacity = new CapacityPolicy { MaxConcurrentUsage = 3 },
                }
            );
        _calendars
            .GetActiveForResourceAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new AvailabilityCalendar
                {
                    ResourceId = _resourceId,
                    TimeZoneId = "UTC",
                    Status = AvailabilityCalendarStatus.Active,
                }
            );
        _resolver
            .ResolveDecisionAsync(
                _resourceId,
                Arg.Any<Core.Domain.Primitives.TimeInterval>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new AvailabilityResolution(
                        AvailabilityDecision.Open,
                        AvailabilitySourceLayer.BaseCalendar,
                        null,
                        false,
                        false
                    )
                )
            );
        _reservations
            .GetActiveAllocationsOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Reservation>());
        _l[Arg.Any<string>()].Returns("localized");
        _handler = new SearchAvailabilityQueryHandler(
            _resources,
            _calendars,
            _reservations,
            _resolver,
            _ids,
            _currentUser,
            _l,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static SearchAvailabilityQuery Query(int quantity = 1) =>
        new(
            "resource-id",
            "UTC",
            new DateTime(2026, 9, 7, 9, 0, 0),
            new DateTime(2026, 9, 7, 10, 0, 0),
            quantity
        );

    [Fact]
    public async Task Handle_ShouldReturnOpenAndRemainingCapacity()
    {
        var result = await _handler.Handle(Query(2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsAvailable.Should().BeTrue();
        result.Value.MaximumCapacity.Should().Be(3);
        result.Value.RemainingCapacity.Should().Be(3);
        result.Value.StartUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task Handle_ShouldRejectWhenOpenIntervalLacksRequestedCapacity()
    {
        _reservations
            .GetActiveAllocationsOverlappingAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([new Reservation { Quantity = 2 }]);

        var result = await _handler.Handle(Query(2), CancellationToken.None);

        result.Value.IsAvailable.Should().BeFalse();
        result.Value.ReasonCode.Should().Be("availability.capacityInsufficient");
        result.Value.RemainingCapacity.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldFailTenantIsolated_WhenResourceIsNotVisible()
    {
        _resources
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns((SchedulableResource?)null);

        var result = await _handler.Handle(Query(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldNotResolveAvailability_WhenResourceIsOutsideTheOperationalScope()
    {
        var deniedHandler = new SearchAvailabilityQueryHandler(
            _resources,
            _calendars,
            _reservations,
            _resolver,
            _ids,
            _currentUser,
            _l,
            VenueOperationalScopeGuardTestDouble.Deny()
        );

        var result = await deniedHandler.Handle(Query(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _calendars
            .DidNotReceive()
            .GetActiveForResourceAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _resolver
            .DidNotReceive()
            .ResolveDecisionAsync(
                Arg.Any<Guid>(),
                Arg.Any<Core.Domain.Primitives.TimeInterval>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(AvailabilitySourceLayer.BaseCalendar, "availability.baseClosed")]
    [InlineData(AvailabilitySourceLayer.Exception, "availability.exceptionClosed")]
    [InlineData(AvailabilitySourceLayer.Blackout, "availability.blackout")]
    [InlineData(AvailabilitySourceLayer.Maintenance, "availability.maintenance")]
    public async Task Handle_ShouldExposeTheSharedResolverClosingLayer(
        AvailabilitySourceLayer layer,
        string expectedReasonCode
    )
    {
        _resolver
            .ResolveDecisionAsync(
                _resourceId,
                Arg.Any<Core.Domain.Primitives.TimeInterval>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new AvailabilityResolution(
                        AvailabilityDecision.Closed,
                        layer,
                        "operator reason",
                        false,
                        false
                    )
                )
            );

        var result = await _handler.Handle(Query(), CancellationToken.None);

        result.Value.IsAvailable.Should().BeFalse();
        result.Value.DecidingLayer.Should().Be(layer);
        result.Value.ReasonCode.Should().Be(expectedReasonCode);
        result.Value.Reason.Should().Be("operator reason");
    }

    [Fact]
    public async Task Handle_ShouldExcludeUnpublishedResource()
    {
        _resources
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    Name = "Draft court",
                    PublicationStatus = PublicationStatus.Draft,
                    Capacity = new CapacityPolicy { MaxConcurrentUsage = 3 },
                }
            );

        var result = await _handler.Handle(Query(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _resolver
            .DidNotReceive()
            .ResolveDecisionAsync(
                Arg.Any<Guid>(),
                Arg.Any<Core.Domain.Primitives.TimeInterval>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_ShouldRejectNonPositiveQuantity(int quantity)
    {
        var result = await _handler.Handle(Query(quantity), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
    }

    [Fact]
    public async Task Handle_ShouldRejectIntervalsLongerThanTwentyFourHours()
    {
        var query = Query() with { EndLocal = Query().StartLocal.AddHours(25) };

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
    }

    [Fact]
    public async Task Handle_ShouldRejectClientTimezoneThatDoesNotMatchCalendarTruth()
    {
        _calendars
            .GetActiveForResourceAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new AvailabilityCalendar
                {
                    ResourceId = _resourceId,
                    TimeZoneId = "Africa/Cairo",
                    Status = AvailabilityCalendarStatus.Active,
                }
            );

        var result = await _handler.Handle(Query(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidTimezone);
        await _resolver
            .DidNotReceive()
            .ResolveDecisionAsync(
                Arg.Any<Guid>(),
                Arg.Any<Core.Domain.Primitives.TimeInterval>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldConvertVenueLocalWallClockToUtc()
    {
        _calendars
            .GetActiveForResourceAsync(
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new AvailabilityCalendar
                {
                    ResourceId = _resourceId,
                    TimeZoneId = "Africa/Cairo",
                    Status = AvailabilityCalendarStatus.Active,
                }
            );
        Core.Domain.Primitives.TimeInterval? captured = null;
        _resolver
            .ResolveDecisionAsync(
                _resourceId,
                Arg.Do<Core.Domain.Primitives.TimeInterval>(i => captured = i),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new AvailabilityResolution(
                        AvailabilityDecision.Open,
                        AvailabilitySourceLayer.BaseCalendar,
                        null,
                        false,
                        false
                    )
                )
            );
        var query = Query() with
        {
            TimeZoneId = "Africa/Cairo",
            StartLocal = new DateTime(2026, 9, 7, 9, 0, 0),
            EndLocal = new DateTime(2026, 9, 7, 10, 0, 0),
        };

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.Value.StartUtc.Should().Be(new DateTime(2026, 9, 7, 6, 0, 0, DateTimeKind.Utc));
        captured.Value.EndUtc.Should().Be(new DateTime(2026, 9, 7, 7, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Handle_ShouldRejectNonexistentDstWallClockTime()
    {
        var result = await _handler.Handle(
            Query() with
            {
                TimeZoneId = "America/New_York",
                StartLocal = new DateTime(2026, 3, 8, 2, 30, 0),
                EndLocal = new DateTime(2026, 3, 8, 3, 30, 0),
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NonexistentLocalTime);
    }

    [Fact]
    public async Task Handle_ShouldResolveAmbiguousDstWallClockToEarlierUtcInstant()
    {
        var localStart = new DateTime(2026, 11, 1, 1, 30, 0, DateTimeKind.Unspecified);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var expectedUtc = DateTime.SpecifyKind(
            localStart - zone.GetAmbiguousTimeOffsets(localStart).Max(),
            DateTimeKind.Utc
        );
        _calendars
            .GetActiveForResourceAsync(_resourceId, expectedUtc, Arg.Any<CancellationToken>())
            .Returns(
                new AvailabilityCalendar
                {
                    ResourceId = _resourceId,
                    TimeZoneId = "America/New_York",
                    Status = AvailabilityCalendarStatus.Active,
                }
            );

        var result = await _handler.Handle(
            Query() with
            {
                TimeZoneId = "America/New_York",
                StartLocal = localStart,
                EndLocal = new DateTime(2026, 11, 1, 2, 30, 0),
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.StartUtc.Should().Be(expectedUtc);
    }

    [Fact]
    public void Query_RequiresVenueFeatureGate()
    {
        Query().RequiredFeatureName.Should().Be("Venue.Enabled");
    }
}
