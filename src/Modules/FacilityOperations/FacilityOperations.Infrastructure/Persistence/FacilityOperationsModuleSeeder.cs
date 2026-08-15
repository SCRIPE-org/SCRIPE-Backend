using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FacilityOperations.Infrastructure.Persistence;

/// <summary>
/// FacilityOperations module seeder — registered via DI, invoked by the CLI seed runner.
/// Implements IModuleSeeder so the CLI can discover and run seeders automatically.
///
/// To add custom seeding logic:
///   1. Create seeder classes in the Seeding/ folder
///   2. Call them from SeedAsync() below
///   3. No changes needed in Program.cs — it's fully auto-wired!
/// </summary>
public class FacilityOperationsModuleSeeder : IModuleSeeder
{
    public string ModuleName => "FacilityOperations";
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("FacilityOperationsSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<FacilityOperationsDbContext>();

        logger.LogInformation("Applying pending FacilityOperations migrations...");
        await context.Database.MigrateAsync(ct);

        // Add custom seeding logic here:
        // await MyEntitySeeder.SeedIfEmptyAsync(context, logger, ct);

        logger.LogInformation("FacilityOperations seeding complete ✅");
    }

    public Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        // Override this to add dev/test data seeding
        return SeedAsync(serviceProvider, ct);
    }
}
