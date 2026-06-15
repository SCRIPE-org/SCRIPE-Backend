using Compliance.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence;

/// <summary>
/// Compliance module startup seeder — applies pending migrations and seeds foundational metadata.
/// Registered as IHostedService so it runs before the app starts accepting requests.
/// </summary>
public class ComplianceStartupSeeder(
    IServiceProvider serviceProvider,
    ILogger<ComplianceStartupSeeder> logger,
    IConfiguration configuration
) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ComplianceDbContext>();

        logger.LogInformation("Applying pending Compliance migrations...");
        await context.Database.MigrateAsync(ct);

        var isSeedingEnabled = configuration.GetValue<bool>("SeedDatabase:Enabled", true)
            || System.Array.Exists(System.Environment.GetCommandLineArgs(), arg => arg.Equals("--seed", System.StringComparison.OrdinalIgnoreCase));
        if (!isSeedingEnabled)
        {
            logger.LogInformation("Database seeding is disabled in configuration. Skipping Compliance data seed.");
            return;
        }

        logger.LogInformation("Seeding foundational Compliance metadata...");
        await SeedFoundationalDataAsync(context, ct);

        logger.LogInformation("Compliance startup seeding complete ✅");
    }

    private async Task SeedFoundationalDataAsync(ComplianceDbContext context, CancellationToken ct)
    {
        // 1. Seed Regulations
        await RegulationProfileSeeder.EnsureAsync(context, logger, ct);

        // 2. Seed Consent Purposes
        await ConsentPurposeSeeder.EnsureAsync(context, logger, ct);

        // 3. Seed Data Inventory (Platform PII Map)
        await DataInventorySeeder.EnsureAsync(context, logger, ct);

        // 4. Seed Default Retention Policies
        await RetentionPolicySeeder.EnsureAsync(context, logger, ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
