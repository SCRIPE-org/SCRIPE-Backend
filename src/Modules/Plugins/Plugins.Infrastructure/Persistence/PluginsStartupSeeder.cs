using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Plugins.Infrastructure.Persistence;

/// <summary>
/// Plugins module seeder — applies pending EF Core migrations for the Plugins schema.
/// Business data seeding remains deferred alongside the module's providers and registration.
/// </summary>
public class PluginsStartupSeeder(ILogger<PluginsStartupSeeder> logger) : IModuleSeeder
{
    public string ModuleName => "Plugins";
    public int Order => 30;

    public async Task SeedAsync(IServiceProvider sp, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PluginsDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending Plugins migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }
        logger.LogInformation(
            "Plugins schema migration complete ✅ (module business data deferred)"
        );
    }
}
