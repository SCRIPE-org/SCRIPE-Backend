using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Core shared infrastructure seeder — ensures the "core" schema and its durable sequence
/// counter and idempotency migrations are applied cleanly on startup or CLI seeding.
/// </summary>
public sealed class CoreModuleSeeder : IModuleSeeder
{
    /// <inheritdoc />
    public string ModuleName => "Core";

    /// <inheritdoc />
    public int Order => -100;

    /// <inheritdoc />
    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CoreSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetService<CoreDbContext>();
        if (context is null || !context.Database.IsRelational())
        {
            return;
        }

        logger.LogInformation("Applying pending Core schema migrations...");
        await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
            scope.ServiceProvider,
            context,
            ct
        );
    }
}
