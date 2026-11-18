using Core.Infrastructure.Architecture;
using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static async Task SeedBlackoutsAndMaintenanceAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        ILogger logger,
        CancellationToken ct
    )
    {
        // 1. Ahly Main Pitch Turf Aeration
        if (resources.TryGetValue("PITCH-11V11", out var ahlyPitch))
        {
            if (
                !await context
                    .MaintenanceBlocks.IgnoreQueryFilters()
                    .AnyAsync(m => m.ResourceId == ahlyPitch.Id, ct)
            )
            {
                await context.MaintenanceBlocks.AddAsync(
                    new MaintenanceBlock
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.AhlyTenantId,
                        ResourceId = ahlyPitch.Id,
                        StartUtc = DateTime.UtcNow.AddDays(3).Date.AddHours(6),
                        EndUtc = DateTime.UtcNow.AddDays(3).Date.AddHours(10),
                        TimeZoneId = "Africa/Cairo",
                        HardBlock = true,
                        Reason =
                            "FIFA turf aeration, laser leveling, and seasonal irrigation system testing",
                        CreatedAt = DateTime.UtcNow.AddDays(-2),
                    },
                    ct
                );
            }
        }

        // 2. Falcons Center Court Glass Structural Inspection
        if (resources.TryGetValue("COURT-PADEL-1", out var falconCourt))
        {
            if (
                !await context
                    .Blackouts.IgnoreQueryFilters()
                    .AnyAsync(b => b.ResourceId == falconCourt.Id, ct)
            )
            {
                await context.Blackouts.AddAsync(
                    new Blackout
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.FalconTenantId,
                        ResourceId = falconCourt.Id,
                        StartUtc = DateTime.UtcNow.AddDays(5).Date.AddHours(8),
                        EndUtc = DateTime.UtcNow.AddDays(5).Date.AddHours(12),
                        TimeZoneId = "Asia/Dubai",
                        HardBlock = false,
                        Reason =
                            "Panoramic tempered glass structural inspection and LED illumination recalibration",
                        CreatedAt = DateTime.UtcNow.AddDays(-1),
                    },
                    ct
                );
            }
        }

        // 3. Apex Olympic Pool Filtration Backwash
        if (resources.TryGetValue("LANE-COMP-1", out var apexLane))
        {
            if (
                !await context
                    .MaintenanceBlocks.IgnoreQueryFilters()
                    .AnyAsync(m => m.ResourceId == apexLane.Id, ct)
            )
            {
                await context.MaintenanceBlocks.AddAsync(
                    new MaintenanceBlock
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.ApexTenantId,
                        ResourceId = apexLane.Id,
                        StartUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(4),
                        EndUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(7),
                        TimeZoneId = "America/Chicago",
                        HardBlock = true,
                        Reason =
                            "Olympic pool filtration system backwash and automated chemical calibration",
                        CreatedAt = DateTime.UtcNow.AddDays(-3),
                    },
                    ct
                );
            }
        }

        // 4. Arab Contractors Main Stadium Pitch Irrigation & Turf Inspection
        if (resources.TryGetValue("ACFC-PITCH-11V11", out var acfcPitch))
        {
            if (
                !await context
                    .MaintenanceBlocks.IgnoreQueryFilters()
                    .AnyAsync(m => m.ResourceId == acfcPitch.Id, ct)
            )
            {
                await context.MaintenanceBlocks.AddAsync(
                    new MaintenanceBlock
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.ArabContractorsTenantId,
                        ResourceId = acfcPitch.Id,
                        StartUtc = DateTime.UtcNow.AddDays(4).Date.AddHours(5),
                        EndUtc = DateTime.UtcNow.AddDays(4).Date.AddHours(8),
                        TimeZoneId = "Africa/Cairo",
                        HardBlock = true,
                        Reason =
                            "Othman Ahmed Othman Stadium FIFA turf aeration and floodlight calibration",
                        CreatedAt = DateTime.UtcNow.AddDays(-1),
                    },
                    ct
                );
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded venue maintenance blocks and operational blackouts");
    }
}
