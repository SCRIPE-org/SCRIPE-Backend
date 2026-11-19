using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Persistence;

/// <summary>
/// DataTransfer module seeder — registered via DI, invoked by the CLI seed runner.
/// Implements IModuleSeeder so the CLI can discover and run seeders automatically.
///
/// To add custom seeding logic:
///   1. Create seeder classes in the Seeding/ folder
///   2. Call them from SeedAsync() below
///   3. No changes needed in Program.cs — it's fully auto-wired!
/// </summary>
public class DataTransferModuleSeeder : IModuleSeeder
{
    public string ModuleName => "DataTransfer";
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("DataTransferSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DataTransferDbContext>();

        logger.LogInformation("Applying pending DataTransfer migrations...");
        await context.Database.MigrateAsync(ct);

        // Add custom seeding logic here:
        // await MyEntitySeeder.SeedIfEmptyAsync(context, logger, ct);

        logger.LogInformation("DataTransfer seeding complete ✅");
    }

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        await SeedAsync(serviceProvider, ct);

        using var scope = serviceProvider.CreateScope();
        var devSeeder = scope
            .ServiceProvider.GetServices<IModuleDevDataSeeder>()
            .FirstOrDefault(s =>
                s.ModuleName.Equals(ModuleName, StringComparison.OrdinalIgnoreCase)
            );

        if (devSeeder != null)
        {
            await devSeeder.SeedDevAsync(scope.ServiceProvider, ct);
        }
    }
}
