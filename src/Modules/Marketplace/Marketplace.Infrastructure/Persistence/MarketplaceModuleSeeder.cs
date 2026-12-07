using Core.Application.Abstractions.Seeding;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Marketplace.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Marketplace.Infrastructure.Persistence;

/// <summary>
/// Marketplace module seeder — registered via DI, invoked by <c>DatabaseSeeder</c>.
/// Applies pending schema migrations unconditionally, and seeds catalog/commission defaults
/// only when Marketplace is actively enabled (providers registered).
/// </summary>
public class MarketplaceModuleSeeder : IModuleSeeder
{
    /// <summary>Gets the module identifier used by the CLI for selective seeding.</summary>
    public string ModuleName => "Marketplace";

    /// <summary>Gets the execution order.</summary>
    public int Order => 100;

    /// <summary>
    /// Applies pending Marketplace migrations, and seeds baseline categories and commission
    /// settings when the module's providers are active.
    /// </summary>
    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("MarketplaceSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending Marketplace migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }

        var isModuleActive = scope
            .ServiceProvider.GetServices<IModulePermissionProvider>()
            .Any(p => p.ModuleName.Equals(ModuleName, StringComparison.OrdinalIgnoreCase));

        if (!isModuleActive)
        {
            logger.LogInformation(
                "Marketplace module is business-deferred (providers disabled); schema migrations applied and catalog seeding skipped."
            );
            return;
        }

        // Seed default marketplace categories
        await AppCategorySeeder.SeedIfEmptyAsync(context, logger, ct);

        // Seed the commission-rate settings singleton
        await MarketplaceCommissionSettingsSeeder.SeedIfEmptyAsync(context, logger, ct);

        logger.LogInformation("Marketplace seeding complete ✅");
    }
}
