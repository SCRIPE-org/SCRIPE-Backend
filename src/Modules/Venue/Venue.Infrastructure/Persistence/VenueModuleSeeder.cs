using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence;

/// <summary>
/// Venue module seeder — registered via DI, invoked by the CLI seed runner.
/// Implements IModuleSeeder so the CLI can discover and run seeders automatically.
/// </summary>
public class VenueModuleSeeder : IModuleSeeder
{
    /// <inheritdoc />
    public string ModuleName => "Venue";

    /// <inheritdoc />
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    /// <summary>
    /// Applies pending Venue database migrations across the configured provider.
    /// </summary>
    /// <param name="serviceProvider">Root service provider used to resolve scoped infrastructure services.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("VenueSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<VenueDbContext>();

        logger.LogInformation("Applying pending Venue migrations...");
        try
        {
            await context.Database.MigrateAsync(ct);
            logger.LogInformation("Venue seeding complete ✅");
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Venue migrations warning (tables may already exist): {Message}",
                ex.Message
            );
        }
    }

    /// <summary>
    /// Ensures schema migrations are applied and executes the registered Venue development data seeder.
    /// </summary>
    /// <param name="serviceProvider">Root service provider.</param>
    /// <param name="ct">Cancellation token.</param>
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
