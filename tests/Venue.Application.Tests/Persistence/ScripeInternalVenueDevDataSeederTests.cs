using AstraFlow.Assertions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Venue.Domain.Entities;
using Venue.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence.Seeding;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// Verifies relational SQLite idempotency and party-linkage integrity for the SCRIPE Demo Arena
/// inside <see cref="VenueDevDataSeeder"/>.
/// </summary>
public sealed class ScripeInternalVenueDevDataSeederTests
{
    /// <summary>
    /// Ensures double execution of <see cref="VenueDevDataSeeder.SeedDevAsync"/> seeds the
    /// SCRIPE Demo Arena facility, schedulable resources, and reservations linked strictly to real
    /// SCRIPE demo party IDs without expanded-reservation leakage or duplicate rows.
    /// </summary>
    /// <returns>A task representing the asynchronous Venue development seeding verification.</returns>
    [Fact]
    public async Task SeedDevAsync_SeedsScripeDemoArenaIdempotently_UsingRealScripeDemoParties()
    {
        await using var harness = new ReservationRepositoryTestHarness();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => harness.CreateContext(Guid.Empty));

        await using var sp = services.BuildServiceProvider();
        var seeder = new VenueDevDataSeeder();

        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verifyCtx = harness.CreateContext(InternalTenantConstants.ScripeTenantId);
        var scripeId = InternalTenantConstants.ScripeTenantId;

        var facility = await verifyCtx
            .Facilities.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == DevSeedConstants.ScripeDemoArenaFacilityId);
        facility.Should().NotBeNull();
        facility!.TenantId.Should().Be(scripeId);

        var resources = await verifyCtx
            .SchedulableResources.IgnoreQueryFilters()
            .Where(r => r.TenantId == scripeId && !r.IsDeleted)
            .ToListAsync();
        resources
            .Select(r => r.Id)
            .Should()
            .BeEquivalentTo([
                DevSeedConstants.ScripeDemoPitchResourceId,
                DevSeedConstants.ScripeDemoPadelResourceId,
            ]);

        var reservations = await verifyCtx
            .Reservations.IgnoreQueryFilters()
            .Where(r => r.TenantId == scripeId && !r.IsDeleted)
            .ToListAsync();
        reservations.Should().HaveCount(7);
        reservations.Should().OnlyContain(r => r.ReservationNumber.StartsWith("RES-SCRIPE-"));

        HashSet<Guid> allowedScripePartyIds =
        [
            DevSeedConstants.ScripeDemoClubOrgPartyId,
            DevSeedConstants.ScripeDemoFederationOrgPartyId,
            DevSeedConstants.ScripeDemoDirectorPartyId,
            DevSeedConstants.ScripeDemoOpsLeadPartyId,
            DevSeedConstants.ScripeDemoCoachPartyId,
        ];

        foreach (var reservation in reservations)
        {
            allowedScripePartyIds.Should().Contain(reservation.CustomerPartyId);
            allowedScripePartyIds.Should().Contain(reservation.BookerPartyId);
            allowedScripePartyIds.Should().Contain(reservation.PayerPartyId);
        }

        reservations
            .Select(r => r.Status)
            .Should()
            .Contain([
                ReservationStatus.Completed,
                ReservationStatus.CheckedIn,
                ReservationStatus.Confirmed,
                ReservationStatus.Requested,
                ReservationStatus.Cancelled,
                ReservationStatus.Held,
            ]);

        var activeHold = await verifyCtx
            .BookingHolds.IgnoreQueryFilters()
            .Where(h => h.TenantId == scripeId && h.Status == BookingHoldStatus.Active)
            .ToListAsync();
        activeHold.Should().ContainSingle();

        var maintenanceBlocks = await verifyCtx
            .MaintenanceBlocks.IgnoreQueryFilters()
            .Where(m => m.TenantId == scripeId && !m.IsDeleted)
            .ToListAsync();
        maintenanceBlocks.Should().ContainSingle();
    }
}
