using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hrms.Infrastructure.Persistence;

/// <summary>
/// Hrms module seeder — registered via DI, invoked by the CLI seed runner.
/// Implements IModuleSeeder so the CLI can discover and run seeders automatically.
///
/// To add custom seeding logic:
///   1. Create seeder classes in the Seeding/ folder
///   2. Call them from SeedAsync() below
///   3. No changes needed in Program.cs — it's fully auto-wired!
/// </summary>
public class HrmsModuleSeeder : IModuleSeeder
{
    public string ModuleName => "Hrms";
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("HrmsSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();

        logger.LogInformation("Applying pending Hrms migrations...");
        await context.Database.MigrateAsync(ct);

        // Add custom seeding logic here:
        // await MyEntitySeeder.SeedIfEmptyAsync(context, logger, ct);

        logger.LogInformation("Hrms seeding complete ✅");
    }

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
