using Core.Application.Localization;
using Core.Domain.Primitives;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Application.Services;
using ResourceSchedulingBooking.Domain.Availability;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Tests.Services;

public sealed class AvailabilityProjectionResolverTests
{
    private static readonly Guid ResourceId = Guid.NewGuid();
    private static readonly Guid CalendarId = Guid.NewGuid();
    private static readonly TimeInterval Interval = new(
        new DateTime(2026, 9, 7, 9, 0, 0, DateTimeKind.Utc),
        new DateTime(2026, 9, 7, 10, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task SearchDecisionAndHoldProjection_AgreeForTheSameInputs()
    {
        var resolver = CreateResolver(out _, out _, out _, out _);

        var searchDecision = await resolver.ResolveDecisionAsync(ResourceId, Interval);
        var holdProjection = await resolver.ResolveAsync(ResourceId, Interval);

        searchDecision.Value.Decision.Should().Be(AvailabilityDecision.Open);
        holdProjection.Value.OpenIntervals.Should().ContainSingle().Which.Should().Be(Interval);
    }

    [Fact]
    public async Task PartialClosure_IsClosedForBothSearchAndHoldProjection()
    {
        var resolver = CreateResolver(out var exceptions, out _, out _, out _);
        exceptions.GetOverlappingAsync(
                ResourceId, Interval.StartUtc, Interval.EndUtc, Arg.Any<CancellationToken>())
            .Returns([
                new AvailabilityException
                {
                    Id = Guid.NewGuid(), ResourceId = ResourceId,
                    StartUtc = Interval.StartUtc.AddMinutes(30), EndUtc = Interval.EndUtc,
                    TimeZoneId = "UTC", Mode = AvailabilityExceptionMode.Closed,
                    Reason = "partial closure",
                },
            ]);

        var searchDecision = await resolver.ResolveDecisionAsync(ResourceId, Interval);
        var holdProjection = await resolver.ResolveAsync(ResourceId, Interval);

        searchDecision.Value.Decision.Should().Be(AvailabilityDecision.Closed);
        holdProjection.Value.OpenIntervals.Should().BeEmpty();
    }

    [Fact]
    public void DependencyInjection_UsesOneResolverInstanceForSearchAndHoldContracts()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<IAvailabilityCalendarRepository>());
        services.AddSingleton(Substitute.For<IAvailabilityWindowRepository>());
        services.AddSingleton(Substitute.For<IAvailabilityExceptionRepository>());
        services.AddSingleton(Substitute.For<IBlackoutRepository>());
        services.AddSingleton(Substitute.For<IMaintenanceBlockRepository>());
        services.AddSingleton(Substitute.For<ILocalizer>());
        services.AddResourceSchedulingBookingApplication();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var searchResolver = scope.ServiceProvider.GetRequiredService<IAvailabilityDecisionResolver>();
        var holdResolver = scope.ServiceProvider.GetRequiredService<IAvailabilityProjectionResolver>();

        searchResolver.Should().BeSameAs(holdResolver);
        searchResolver.Should().BeOfType<AvailabilityProjectionResolver>();
    }

    private static AvailabilityProjectionResolver CreateResolver(
        out IAvailabilityExceptionRepository exceptions,
        out IBlackoutRepository blackouts,
        out IMaintenanceBlockRepository maintenance,
        out IAvailabilityWindowRepository windows)
    {
        var calendars = Substitute.For<IAvailabilityCalendarRepository>();
        windows = Substitute.For<IAvailabilityWindowRepository>();
        exceptions = Substitute.For<IAvailabilityExceptionRepository>();
        blackouts = Substitute.For<IBlackoutRepository>();
        maintenance = Substitute.For<IMaintenanceBlockRepository>();
        var localizer = Substitute.For<ILocalizer>();

        calendars.GetActiveForResourceAsync(ResourceId, Interval.StartUtc, Arg.Any<CancellationToken>())
            .Returns(new AvailabilityCalendar
            {
                Id = CalendarId, ResourceId = ResourceId, TimeZoneId = "UTC",
                EffectiveFrom = Interval.StartUtc.AddDays(-1),
                EffectiveTo = Interval.EndUtc.AddDays(1),
                Status = AvailabilityCalendarStatus.Active,
            });
        windows.GetByCalendarIdAsync(CalendarId, Arg.Any<CancellationToken>())
            .Returns([
                new AvailabilityWindow
                {
                    Id = Guid.NewGuid(), ResourceId = ResourceId,
                    AvailabilityCalendarId = CalendarId, DayOfWeek = DayOfWeek.Monday,
                    StartLocal = new TimeOnly(9, 0), EndLocal = new TimeOnly(17, 0),
                },
            ]);
        exceptions.GetOverlappingAsync(
                ResourceId, Interval.StartUtc, Interval.EndUtc, Arg.Any<CancellationToken>())
            .Returns([]);
        blackouts.GetOverlappingAsync(
                ResourceId, Interval.StartUtc, Interval.EndUtc, Arg.Any<CancellationToken>())
            .Returns([]);
        maintenance.GetOverlappingAsync(
                ResourceId, Interval.StartUtc, Interval.EndUtc, Arg.Any<CancellationToken>())
            .Returns([]);

        return new AvailabilityProjectionResolver(
            calendars, windows, exceptions, blackouts, maintenance, localizer);
    }
}
