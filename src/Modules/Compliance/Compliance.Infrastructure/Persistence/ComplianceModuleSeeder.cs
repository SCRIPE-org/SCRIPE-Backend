using Compliance.Infrastructure.Persistence.Seeding;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence;

/// <summary>
/// Compliance module startup seeder — applies pending migrations and seeds foundational metadata.
/// Registered as IModuleSeeder and IHostedService so it runs during application startup or CLI database seeding.
/// </summary>
public class ComplianceStartupSeeder(
    IServiceProvider serviceProvider,
    ILogger<ComplianceStartupSeeder> logger,
    IConfiguration configuration
) : IModuleSeeder, IHostedService
{
    public string ModuleName => "Compliance";
    public int Order => 20;

    public async Task SeedAsync(IServiceProvider sp, CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested)
            return;

        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ComplianceDbContext>();

        logger.LogInformation("Applying pending Compliance migrations...");
        try
        {
            await context.Database.MigrateAsync(ct);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Compliance migration application canceled due to host shutdown.");
            return;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Warning: Failed to apply pending Compliance migrations automatically. Proceeding with seeding..."
            );
        }

        if (ct.IsCancellationRequested)
            return;

        logger.LogInformation("Seeding foundational Compliance metadata...");
        try
        {
            await SeedFoundationalDataAsync(context, ct);
            logger.LogInformation("Compliance startup seeding complete ✅");
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Compliance data seeding canceled due to host shutdown.");
        }
    }

    public async Task SeedDevAsync(IServiceProvider sp, CancellationToken ct = default)
    {
        await SeedAsync(sp, ct);
        var devSeeder = sp.GetServices<IModuleDevDataSeeder>()
            .FirstOrDefault(s =>
                s.ModuleName.Equals(ModuleName, StringComparison.OrdinalIgnoreCase)
            );
        if (devSeeder != null)
        {
            await devSeeder.SeedDevAsync(sp, ct);
        }
    }

    public async Task StartAsync(CancellationToken ct)
    {
        var isCliSeedMode = System.Array.Exists(
            System.Environment.GetCommandLineArgs(),
            arg => arg.StartsWith("--seed", System.StringComparison.OrdinalIgnoreCase)
        );

        var isSeedingEnabled =
            configuration.GetValue<bool>("SeedDatabase:Enabled", true) || isCliSeedMode;

        if (!isSeedingEnabled)
        {
            logger.LogInformation(
                "Database seeding is disabled in configuration. Skipping Compliance data seed."
            );
            return;
        }

        // In CLI seed mode, DatabaseSeeder orchestrates calling IModuleSeeder.SeedAsync
        if (!isCliSeedMode)
        {
            await SeedAsync(serviceProvider, ct);
        }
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
