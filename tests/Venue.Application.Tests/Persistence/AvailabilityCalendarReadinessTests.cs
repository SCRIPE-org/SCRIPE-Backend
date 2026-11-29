using AstraFlow.Assertions;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

public sealed class AvailabilityCalendarReadinessTests
{
    private static readonly DateTime InstantUtc = new(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task FutureActiveCalendar_DoesNotSatisfyCurrentPublicationReadiness()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);

        await using var context = harness.CreateContext(tenantId);
        var calendar = new AvailabilityCalendar
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ResourceId = resourceId,
            TimeZoneId = "UTC",
            Status = AvailabilityCalendarStatus.Active,
            EffectiveFrom = InstantUtc.AddDays(1),
        };
        calendar.Windows.Add(
            new AvailabilityWindow
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ResourceId = resourceId,
                AvailabilityCalendarId = calendar.Id,
                DayOfWeek = DayOfWeek.Monday,
                StartLocal = new TimeOnly(9, 0),
                EndLocal = new TimeOnly(17, 0),
            }
        );
        context.AvailabilityCalendars.Add(calendar);
        await context.SaveChangesAsync();

        var usable = await harness
            .CreateCalendarRepository(context)
            .HasAnyUsableActiveCalendarAsync(resourceId, InstantUtc);

        usable.Should().BeFalse();
    }

    [Fact]
    public async Task CalendarEndingAtInstant_DoesNotSatisfyReadiness_EndIsExclusive()
    {
        var usable = await IsUsableAsync(InstantUtc.AddDays(-1), InstantUtc, withWindow: true);

        usable.Should().BeFalse();
    }

    [Fact]
    public async Task CalendarStartingAtInstant_SatisfiesReadiness_StartIsInclusive()
    {
        var usable = await IsUsableAsync(InstantUtc, InstantUtc.AddDays(1), withWindow: true);

        usable.Should().BeTrue();
    }

    [Fact]
    public async Task ActiveEffectiveCalendarWithoutWindows_DoesNotSatisfyReadiness()
    {
        var usable = await IsUsableAsync(InstantUtc.AddDays(-1), null, withWindow: false);

        usable.Should().BeFalse();
    }

    private static async Task<bool> IsUsableAsync(
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        bool withWindow
    )
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        await using var context = harness.CreateContext(tenantId);
        var calendar = new AvailabilityCalendar
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ResourceId = resourceId,
            TimeZoneId = "UTC",
            Status = AvailabilityCalendarStatus.Active,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
        };
        if (withWindow)
        {
            calendar.Windows.Add(
                new AvailabilityWindow
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceId = resourceId,
                    AvailabilityCalendarId = calendar.Id,
                    DayOfWeek = DayOfWeek.Monday,
                    StartLocal = new TimeOnly(9, 0),
                    EndLocal = new TimeOnly(17, 0),
                }
            );
        }
        context.AvailabilityCalendars.Add(calendar);
        await context.SaveChangesAsync();

        return await harness
            .CreateCalendarRepository(context)
            .HasAnyUsableActiveCalendarAsync(resourceId, InstantUtc);
    }
}
