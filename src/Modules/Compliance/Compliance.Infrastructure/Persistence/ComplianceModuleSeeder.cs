using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence;

/// <summary>
/// Compliance module startup seeder — applies pending migrations on startup.
/// Registered as IHostedService so it runs before the app starts accepting requests.
/// </summary>
public class ComplianceStartupSeeder(
    IServiceProvider serviceProvider,
    ILogger<ComplianceStartupSeeder> logger
) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ComplianceDbContext>();

        logger.LogInformation("Applying pending Compliance migrations...");
        await context.Database.MigrateAsync(ct);

        // Add custom seeding logic here:
        // await RegulationProfileSeeder.SeedIfEmptyAsync(context, logger, ct);

        logger.LogInformation("Compliance startup seeding complete ✅");
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
