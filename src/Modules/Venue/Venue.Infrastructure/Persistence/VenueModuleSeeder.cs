using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Venue.Infrastructure.Persistence;

/// <summary>
/// Venue module seeder — registered via DI, invoked by <c>DatabaseSeeder</c>.
/// Applies pending Venue migrations across the configured provider.
/// </summary>
public class VenueModuleSeeder : IModuleSeeder
{
    /// <inheritdoc />
    public string ModuleName => "Venue";

    /// <inheritdoc />
    public int Order => 100;

    /// <summary>
    /// Applies pending Venue database migrations across the configured provider.
    /// </summary>
    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("VenueSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<VenueDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending Venue migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }
        logger.LogInformation("Venue seeding complete ✅");
    }
}
