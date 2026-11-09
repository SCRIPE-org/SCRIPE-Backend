using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

public sealed class AvailabilityCalendarConcurrencyTests
{
    [Fact]
    public async Task AvailabilityCalendar_HasAnExplicitNumericConcurrencyToken()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        await using var context = harness.CreateContext(Guid.NewGuid());

        var entityType = context.Model.FindEntityType(typeof(AvailabilityCalendar));
        var version = entityType!.FindProperty("Version");

        version
            .Should()
            .NotBeNull("calendar replacement needs a provider-neutral persistence CAS token");
        version!.ClrType.Should().Be(typeof(long));
        version.IsConcurrencyToken.Should().BeTrue();
    }

    [Fact]
    public async Task TwoGuardedVersionClaims_WithTheSameExpectedVersion_HaveExactlyOneWinner()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var calendarId = await harness.SeedCalendarAsync(tenantId, resourceId);

        async Task<int> AttemptAsync()
        {
            await using var context = harness.CreateContext(tenantId);
            return await harness
                .CreateCalendarRepository(context)
                .TryAdvanceVersionAsync(calendarId, 1);
        }

        var results = await Task.WhenAll(AttemptAsync(), AttemptAsync());

        results.Should().BeEquivalentTo([0, 1]);
        (await harness.ReadCalendarAsync(tenantId, calendarId))!.Version.Should().Be(2);
    }

    [Fact]
    public async Task RolledBackReplacementClaim_LeavesPreviousVersionAndWindowsValid()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var calendarId = await harness.SeedCalendarAsync(tenantId, resourceId);

        await using (var context = harness.CreateContext(tenantId))
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            var affected = await harness
                .CreateCalendarRepository(context)
                .TryAdvanceVersionAsync(calendarId, 1);
            affected.Should().Be(1);

            var calendar = await context
                .AvailabilityCalendars.Include(c => c.Windows)
                .SingleAsync(c => c.Id == calendarId);
            calendar.Windows.Clear();

            await transaction.RollbackAsync();
        }

        var persisted = await harness.ReadCalendarAsync(tenantId, calendarId);
        persisted!.Version.Should().Be(1);
        persisted.Windows.Should().ContainSingle();
        persisted.Windows.Single().DayOfWeek.Should().Be(DayOfWeek.Monday);
    }

    [Fact]
    public async Task GuardedVersionClaim_IsTenantIsolated()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var ownerTenant = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(ownerTenant);
        var calendarId = await harness.SeedCalendarAsync(ownerTenant, resourceId);

        await using var foreignContext = harness.CreateContext(Guid.NewGuid());
        var affected = await harness
            .CreateCalendarRepository(foreignContext)
            .TryAdvanceVersionAsync(calendarId, 1);

        affected.Should().Be(0);
        (await harness.ReadCalendarAsync(ownerTenant, calendarId))!.Version.Should().Be(1);
    }
}
