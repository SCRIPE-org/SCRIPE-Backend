using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Marketplace.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the MarketplaceCommissionSettings singleton row on first startup.
/// Idempotent -- only inserts if the row doesn't exist. Uses the well-known singleton ID
/// so any subsequent startup finds it.
/// </summary>
public static class MarketplaceCommissionSettingsSeeder
{
    public static async Task SeedIfEmptyAsync(
        MarketplaceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var exists = await context.MarketplaceCommissionSettings.AnyAsync(
            s => s.Id == MarketplaceCommissionSettings.SingletonId,
            ct
        );

        if (exists)
        {
            logger.LogDebug(
                "MarketplaceCommissionSettingsSeeder: Singleton already exists, skipping."
            );
            return;
        }

        var singleton = new MarketplaceCommissionSettings
        {
            Id = MarketplaceCommissionSettings.SingletonId,
            GlobalCommissionRate = 0.20m,
            CreatedAt = DateTime.UtcNow,
        };

        await context.MarketplaceCommissionSettings.AddAsync(singleton, ct);
        await context.SaveChangesAsync(ct);

        logger.LogInformation(
            "MarketplaceCommissionSettingsSeeder: Created singleton with GlobalCommissionRate={Rate:P0}",
            singleton.GlobalCommissionRate
        );
    }
}
