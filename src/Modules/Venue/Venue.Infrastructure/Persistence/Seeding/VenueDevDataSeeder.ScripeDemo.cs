using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>
/// SCRIPE internal showcase facility (<c>SCRIPE Demo Arena</c>), schedulable resources,
/// multi-state reservations, and maintenance block seeding helpers for <see cref="VenueDevDataSeeder"/>.
/// </summary>
public partial class VenueDevDataSeeder
{
    private static IEnumerable<SeedResourceConfig> GetScripeDemoResourceConfigs(
        Guid scripeTenantId
    ) =>
        [
            new()
            {
                TenantId = scripeTenantId,
                SiteId = DevSeedConstants.GetScripeDemoSiteId(scripeTenantId),
                VenueCode = "SCRIPE-DEMO-HQ",
                VenueName = "SCRIPE Demo Arena (Cairo) / ساحة عرض سكرايب (القاهرة)",
                FacilityId = DevSeedConstants.GetScripeDemoArenaFacilityId(scripeTenantId),
                FacilityCode = "DEMO-ARENA-01",
                FacilityName = "SCRIPE Demo Arena / ساحة عرض سكرايب",
                ResourceCode = "SCRIPE-DEMO-PITCH",
                ResourceName = "SCRIPE Showcase 7-a-side Smart Pitch",
                KindCode = "Football",
                TimeZone = InternalTenantConstants.ScripeTimeZone,
                ImageUrl =
                    "https://images.unsplash.com/photo-1529900748604-07564a03e7a6?auto=format&fit=crop&w=1200&q=80",
                ResourceId = DevSeedConstants.GetScripeDemoPitchResourceId(scripeTenantId),
            },
            new()
            {
                TenantId = scripeTenantId,
                SiteId = DevSeedConstants.GetScripeDemoSiteId(scripeTenantId),
                VenueCode = "SCRIPE-DEMO-HQ",
                VenueName = "SCRIPE Demo Arena (Cairo) / ساحة عرض سكرايب (القاهرة)",
                FacilityId = DevSeedConstants.GetScripeDemoArenaFacilityId(scripeTenantId),
                FacilityCode = "DEMO-ARENA-01",
                FacilityName = "SCRIPE Demo Arena / ساحة عرض سكرايب",
                ResourceCode = "SCRIPE-DEMO-PADEL",
                ResourceName = "SCRIPE Showcase Panoramic Padel Court",
                KindCode = "Padel",
                TimeZone = InternalTenantConstants.ScripeTimeZone,
                ImageUrl =
                    "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
                ResourceId = DevSeedConstants.GetScripeDemoPadelResourceId(scripeTenantId),
            },
        ];

    private static async Task SeedScripeDemoReservationsAsync(
        VenueDbContext context,
        Guid scripeTenantId,
        Dictionary<string, SchedulableResource> resources,
        ILogger logger,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        var today = now.Date;

        if (resources.TryGetValue("SCRIPE-DEMO-PITCH", out var demoPitch))
        {
            await SeedReservationAsync(
                context,
                scripeTenantId,
                "RES-SCRIPE-001",
                demoPitch.Id,
                today.AddDays(-3).AddHours(17),
                today.AddDays(-3).AddHours(19),
                DevSeedConstants.GetScripeDemoClubOrgContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoDirectorContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoDirectorContactId(scripeTenantId),
                ReservationStatus.Completed,
                ct
            );

            await SeedReservationAsync(
                context,
                scripeTenantId,
                "RES-SCRIPE-002",
                demoPitch.Id,
                now.AddMinutes(-25),
                now.AddMinutes(65),
                DevSeedConstants.GetScripeDemoCoachContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoCoachContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoClubOrgContactId(scripeTenantId),
                ReservationStatus.CheckedIn,
                ct
            );

            await SeedReservationAsync(
                context,
                scripeTenantId,
                "RES-SCRIPE-003",
                demoPitch.Id,
                today.AddDays(1).AddHours(18),
                today.AddDays(1).AddHours(20),
                DevSeedConstants.GetScripeDemoClubOrgContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoDirectorContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoDirectorContactId(scripeTenantId),
                ReservationStatus.Confirmed,
                ct
            );

            await SeedReservationAsync(
                context,
                scripeTenantId,
                "RES-SCRIPE-004",
                demoPitch.Id,
                today.AddDays(3).AddHours(16),
                today.AddDays(3).AddHours(18),
                DevSeedConstants.GetScripeDemoFederationOrgContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoOpsLeadContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoFederationOrgContactId(scripeTenantId),
                ReservationStatus.Requested,
                ct
            );

            await SeedReservationAsync(
                context,
                scripeTenantId,
                "RES-SCRIPE-005",
                demoPitch.Id,
                today.AddDays(-6).AddHours(14),
                today.AddDays(-6).AddHours(16),
                DevSeedConstants.GetScripeDemoCoachContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoCoachContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoCoachContactId(scripeTenantId),
                ReservationStatus.Cancelled,
                ct
            );

            if (
                !await context
                    .MaintenanceBlocks.IgnoreQueryFilters()
                    .AnyAsync(m => m.TenantId == scripeTenantId && m.ResourceId == demoPitch.Id, ct)
            )
            {
                await context.MaintenanceBlocks.AddAsync(
                    new MaintenanceBlock
                    {
                        Id = Guid.NewGuid(),
                        TenantId = scripeTenantId,
                        ResourceId = demoPitch.Id,
                        StartUtc = today.AddDays(5).AddHours(6),
                        EndUtc = today.AddDays(5).AddHours(9),
                        TimeZoneId = InternalTenantConstants.ScripeTimeZone,
                        HardBlock = true,
                        Reason =
                            "SCRIPE Demo Arena telemetry sensor calibration and FIFA synthetic turf grooming",
                        CreatedAt = now.AddDays(-2),
                    },
                    ct
                );
            }
        }

        if (resources.TryGetValue("SCRIPE-DEMO-PADEL", out var demoPadel))
        {
            await SeedHeldReservationWithHoldAsync(
                context,
                scripeTenantId,
                "RES-SCRIPE-006",
                demoPadel.Id,
                today.AddDays(2).AddHours(19),
                today.AddDays(2).AddHours(20).AddMinutes(30),
                DevSeedConstants.GetScripeDemoFederationOrgContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoOpsLeadContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoOpsLeadContactId(scripeTenantId),
                "dev_hold_scripe_006",
                ct
            );

            await SeedReservationAsync(
                context,
                scripeTenantId,
                "RES-SCRIPE-007",
                demoPadel.Id,
                today.AddDays(1).AddHours(20),
                today.AddDays(1).AddHours(21).AddMinutes(30),
                DevSeedConstants.GetScripeDemoCoachContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoDirectorContactId(scripeTenantId),
                DevSeedConstants.GetScripeDemoClubOrgContactId(scripeTenantId),
                ReservationStatus.Confirmed,
                ct
            );
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "Seeded SCRIPE Demo Arena multi-state reservations, active hold, and maintenance block"
        );
    }
}
