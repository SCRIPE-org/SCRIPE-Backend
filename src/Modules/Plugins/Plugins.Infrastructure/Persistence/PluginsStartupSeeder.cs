using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Plugins.Infrastructure.Persistence;

/// <summary>
/// Hosted service and module seeder that applies pending EF Core migrations for the Plugins module
/// at application startup or CLI database seeding.
/// </summary>
public class PluginsStartupSeeder(
    IServiceProvider serviceProvider,
    ILogger<PluginsStartupSeeder> logger
) : IModuleSeeder, IHostedService
{
    public string ModuleName => "Plugins";
    public int Order => 30;

    public async Task SeedAsync(IServiceProvider sp, CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested)
            return;

        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PluginsDbContext>();

        logger.LogInformation("Applying pending Plugins migrations...");
        try
        {
            await context.Database.MigrateAsync(ct);
            logger.LogInformation("Plugins startup seeding complete ✅");
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Plugins migration application canceled due to host shutdown.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Warning: Failed to apply pending Plugins migrations automatically."
            );
        }
    }

    public async Task SeedDevAsync(IServiceProvider sp, CancellationToken ct = default)
    {
        await SeedAsync(sp, ct);
        var devSeeder = sp.GetServices<IModuleDevDataSeeder>()
            .FirstOrDefault(s =>
                s.ModuleName.Equals(ModuleName, StringComparison.OrdinalIgnoreCase)
            );
        if (devSeeder != null)
        {
            await devSeeder.SeedDevAsync(sp, ct);
        }
    }

    public async Task StartAsync(CancellationToken ct)
    {
        var isCliSeedMode = System.Array.Exists(
            System.Environment.GetCommandLineArgs(),
            arg => arg.StartsWith("--seed", System.StringComparison.OrdinalIgnoreCase)
        );

        // In CLI seed mode, DatabaseSeeder orchestrates calling IModuleSeeder.SeedAsync
        if (!isCliSeedMode)
        {
            await SeedAsync(serviceProvider, ct);
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
