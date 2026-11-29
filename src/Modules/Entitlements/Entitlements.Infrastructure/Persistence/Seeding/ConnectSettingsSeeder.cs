using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the ConnectPlatformSettings singleton row on first startup.
/// Idempotent — only inserts if the row doesn't exist.
/// Uses the well-known singleton ID so any subsequent startup finds it.
/// </summary>
public static class ConnectSettingsSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("ConnectSettingsSeeder");

        // Check if the singleton already exists
        var exists = await db.ConnectPlatformSettings.AnyAsync(s =>
            s.Id == ConnectPlatformSettings.SingletonId
        );

        if (exists)
        {
            logger.LogDebug("ConnectSettingsSeeder: Singleton already exists, skipping.");
            return;
        }

        var singleton = new ConnectPlatformSettings
        {
            Id = ConnectPlatformSettings.SingletonId,
            GlobalCommissionRate = 0.10m, // 10% default
            DefaultPayoutDelayDays = 7,
            ConnectEnabled = true,
            CreatedAt = DateTime.UtcNow,
        };

        await db.ConnectPlatformSettings.AddAsync(singleton);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        logger.LogInformation(
            "ConnectSettingsSeeder: Created singleton with GlobalCommissionRate={Rate:P0}, "
                + "PayoutDelayDays={Days}, ConnectEnabled={Enabled}",
            singleton.GlobalCommissionRate,
            singleton.DefaultPayoutDelayDays,
            singleton.ConnectEnabled
        );
    }
}
