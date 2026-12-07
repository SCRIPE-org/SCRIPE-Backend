using Compliance.Infrastructure.Persistence.Seeding;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence;

/// <summary>
/// Compliance module baseline seeder — applies pending migrations and seeds foundational metadata.
/// Orchestrated exclusively by <c>DatabaseSeeder</c> via <see cref="IModuleSeeder"/>.
/// </summary>
public class ComplianceStartupSeeder(ILogger<ComplianceStartupSeeder> logger) : IModuleSeeder
{
    public string ModuleName => "Compliance";
    public int Order => 20;

    public async Task SeedAsync(IServiceProvider sp, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ComplianceDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending Compliance migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }

        ct.ThrowIfCancellationRequested();

        logger.LogInformation("Seeding foundational Compliance metadata...");
        await SeedFoundationalDataAsync(context, ct);
        logger.LogInformation("Compliance startup seeding complete ✅");
    }

    private async Task SeedFoundationalDataAsync(ComplianceDbContext context, CancellationToken ct)
    {
        await ComplianceTenantBackfillSeeder.EnsureAsync(context, logger, ct);

        // 1. Seed Regulations
        await RegulationProfileSeeder.EnsureAsync(context, logger, ct);

        // 2. Seed Consent Purposes
        await ConsentPurposeSeeder.EnsureAsync(context, logger, ct);

        // 3. Seed Data Inventory (Platform PII Map)
        await DataInventorySeeder.EnsureAsync(context, logger, ct);

        // 4. Seed Default Retention Policies
        await RetentionPolicySeeder.EnsureAsync(context, logger, ct);
    }
}
