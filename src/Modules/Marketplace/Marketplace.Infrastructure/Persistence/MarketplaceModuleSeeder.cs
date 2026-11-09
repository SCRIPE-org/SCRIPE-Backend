using Core.Infrastructure.Architecture;
using Marketplace.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Marketplace.Infrastructure.Persistence;

/// <summary>
/// Marketplace module seeder — registered via DI, invoked by the CLI seed runner.
/// Implements <see cref="IModuleSeeder"/> so the CLI can discover and run seeders automatically.
///
/// Seeder execution order:
///   1. Apply pending migrations
///   2. Seed app categories (if empty)
/// </summary>
public class MarketplaceModuleSeeder : IModuleSeeder
{
    /// <summary>Gets the module identifier used by the CLI for selective seeding.</summary>
    public string ModuleName => "Marketplace";

    /// <summary>
    /// Gets the execution order. Set to 100 to run after Identity (0) and Entitlements (10),
    /// since Marketplace has no cross-module dependencies.
    /// </summary>
    public int Order => 100;

    /// <summary>
    /// Executes the production seeding pipeline: applies pending migrations,
    /// then seeds default app categories if the table is empty.
    /// </summary>
    /// <param name="serviceProvider">The root service provider for scope creation.</param>
    /// <param name="ct">Cancellation token for async operations.</param>
    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("MarketplaceSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();

        logger.LogInformation("Applying pending Marketplace migrations...");
        await context.Database.MigrateAsync(ct);

        // Seed default marketplace categories
        await AppCategorySeeder.SeedIfEmptyAsync(context, logger, ct);

        // Seed the commission-rate settings singleton
        await MarketplaceCommissionSettingsSeeder.SeedIfEmptyAsync(context, logger, ct);

        logger.LogInformation("Marketplace seeding complete ✅");
    }

    /// <summary>
    /// Executes development-mode seeding. Currently delegates to <see cref="SeedAsync"/>
    /// but can be overridden to add sample developer profiles, listings, and test data.
    /// </summary>
    /// <param name="serviceProvider">The root service provider for scope creation.</param>
    /// <param name="ct">Cancellation token for async operations.</param>
    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        await SeedAsync(serviceProvider, ct);
        var devSeeder = serviceProvider
            .GetServices<IModuleDevDataSeeder>()
            .FirstOrDefault(s =>
                s.ModuleName.Equals(ModuleName, StringComparison.OrdinalIgnoreCase)
            );
        if (devSeeder != null)
        {
            await devSeeder.SeedDevAsync(serviceProvider, ct);
        }
    }
}
