using Core.Infrastructure.Architecture;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure;

/// <summary>
/// Entitlements module seeder — registered via DI, invoked by the CLI seed runner.
/// Order = 10 because Entitlements depends on Identity (permissions, tenants).
/// </summary>
public class EntitlementsModuleSeeder : IModuleSeeder
{
    public string ModuleName => "Entitlements";
    public int Order => 10;

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("EntitlementsSeeder");

        logger.LogInformation("Applying pending Entitlements migrations...");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        await context.Database.MigrateAsync(ct);

        logger.LogInformation("Running Entitlements feature seeder...");
        await FeatureSeeder.SeedAsync(serviceProvider);

        logger.LogInformation("Running Entitlements edition seeder...");
        await EditionSeeder.SeedAsync(serviceProvider);

        logger.LogInformation("Entitlements seeding complete ✅");
    }

    public Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        // Entitlements has no dev seeder currently — production seeding is sufficient
        return SeedAsync(serviceProvider, ct);
    }
}
