using AstraFlow.Assertions;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence.Repositories;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// Exercises the translated RSB-only attention predicates against a real relational provider.
/// These are deliberately repository tests: handler mocks cannot prove the half-open interval,
/// calendar-window, or live-hold WHERE clauses that establish the projection's source truth.
/// </summary>
public sealed class VenueAttentionRepositoryTests
{
    private static readonly DateTime AsOfUtc = new(2026, 9, 16, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task PublishedLeafWithoutCurrentCalendar_YieldsWarning_AndCalendarStartIsInclusive()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var resourceId = await SeedPublishedResourceAsync(harness, tenantId, profileId);

        await using var context = harness.CreateContext(tenantId);
        var repository = new VenueAttentionRepository(context);
        var allowedKinds = new[]
        {
            VenueAttentionSignalKind.PublishedResourceWithoutUsableBaseCalendar,
        };

        var missing = await repository.GetPagedAsync([profileId], allowedKinds, AsOfUtc, 1, 20);

        missing.TotalCount.Should().Be(1);
        missing
            .Items.Should()
            .ContainSingle(signal =>
                signal.Kind == VenueAttentionSignalKind.PublishedResourceWithoutUsableBaseCalendar
                && signal.Severity == VenueAttentionSeverity.Warning
                && signal.ResourceId == resourceId
            );

        var calendar = new AvailabilityCalendar
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ResourceId = resourceId,
            TimeZoneId = "UTC",
            Status = AvailabilityCalendarStatus.Active,
            EffectiveFrom = AsOfUtc,
        };
        calendar.Windows.Add(
            new AvailabilityWindow
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ResourceId = resourceId,
                AvailabilityCalendarId = calendar.Id,
                DayOfWeek = DayOfWeek.Tuesday,
                StartLocal = new TimeOnly(9, 0),
                EndLocal = new TimeOnly(17, 0),
            }
        );
        context.AvailabilityCalendars.Add(calendar);
        await context.SaveChangesAsync();

        var usable = await repository.GetPagedAsync([profileId], allowedKinds, AsOfUtc, 1, 20);

        usable
            .TotalCount.Should()
            .Be(0, "a calendar beginning at the evaluation instant is usable");
    }

    [Fact]
    public async Task HardBlackout_UsesHalfOpenOverlap_AndExcludesSoftBlocks()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var resourceId = await SeedPublishedResourceAsync(harness, tenantId, profileId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            AsOfUtc,
            AsOfUtc.AddHours(2),
            ReservationStatus.Confirmed
        );

        await using var context = harness.CreateContext(tenantId);
        context.Blackouts.AddRange(
            new Blackout
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ResourceId = resourceId,
                StartUtc = AsOfUtc.AddHours(2),
                EndUtc = AsOfUtc.AddHours(3),
                TimeZoneId = "UTC",
                HardBlock = true,
                Reason = "Touches only",
            },
            new Blackout
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ResourceId = resourceId,
                StartUtc = AsOfUtc.AddMinutes(30),
                EndUtc = AsOfUtc.AddHours(1),
                TimeZoneId = "UTC",
                HardBlock = false,
                Reason = "Soft operational note",
            },
            new Blackout
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ResourceId = resourceId,
                StartUtc = AsOfUtc.AddMinutes(30),
                EndUtc = AsOfUtc.AddHours(1),
                TimeZoneId = "UTC",
                HardBlock = true,
                Reason = "Safety closure",
            }
        );
        await context.SaveChangesAsync();

        var page = await new VenueAttentionRepository(context).GetPagedAsync(
            [profileId],
            [VenueAttentionSignalKind.HardBlackoutOverlapsLiveAllocation],
            AsOfUtc,
            1,
            20
        );

        page.TotalCount.Should().Be(1);
        page.Items.Should()
            .ContainSingle(signal =>
                signal.Kind == VenueAttentionSignalKind.HardBlackoutOverlapsLiveAllocation
                && signal.ReservationId == reservationId
            );
    }

    [Fact]
    public async Task HardMaintenanceCountsHeldReservationOnlyWhenItsActiveHoldIsLive()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var resourceId = await SeedPublishedResourceAsync(harness, tenantId, profileId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            AsOfUtc,
            AsOfUtc.AddHours(2),
            ReservationStatus.Held
        );
        await harness.SeedHoldAsync(tenantId, reservationId, BookingHoldStatus.Active, AsOfUtc);

        await using var context = harness.CreateContext(tenantId);
        context.MaintenanceBlocks.Add(
            new MaintenanceBlock
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ResourceId = resourceId,
                StartUtc = AsOfUtc.AddMinutes(30),
                EndUtc = AsOfUtc.AddHours(1),
                TimeZoneId = "UTC",
                HardBlock = true,
                Reason = "Safety maintenance",
            }
        );
        await context.SaveChangesAsync();

        var repository = new VenueAttentionRepository(context);
        var kinds = new[] { VenueAttentionSignalKind.HardMaintenanceBlockOverlapsLiveAllocation };
        var expired = await repository.GetPagedAsync([profileId], kinds, AsOfUtc, 1, 20);

        expired.TotalCount.Should().Be(0, "an expiry exactly at as-of is no longer a live hold");

        var hold = context.BookingHolds.Single(item => item.ReservationId == reservationId);
        hold.ExpiresAtUtc = AsOfUtc.AddMinutes(1);
        await context.SaveChangesAsync();

        var live = await repository.GetPagedAsync([profileId], kinds, AsOfUtc, 1, 20);

        live.TotalCount.Should().Be(1);
        live.Items.Should()
            .ContainSingle(signal =>
                signal.Kind == VenueAttentionSignalKind.HardMaintenanceBlockOverlapsLiveAllocation
                && signal.ReservationId == reservationId
            );
    }

    private static async Task<Guid> SeedPublishedResourceAsync(
        ReservationRepositoryTestHarness harness,
        Guid tenantId,
        Guid facilityResourceProfileId
    )
    {
        var resourceId = await harness.SeedResourceAsync(tenantId);
        await using var context = harness.CreateContext(tenantId);
        var resource = context.SchedulableResources.Single(item => item.Id == resourceId);
        resource.FacilityResourceProfileId = facilityResourceProfileId;
        resource.PublicationStatus = PublicationStatus.Published;
        resource.PublishedAtUtc = AsOfUtc.AddDays(-1);
        resource.Capacity = new CapacityPolicy { MaxConcurrentUsage = 1 };
        await context.SaveChangesAsync();
        return resourceId;
    }
}
