using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Plugins.Infrastructure.Persistence;

/// <summary>
/// Hosted service that applies pending EF Core migrations for the Plugins module
/// at application startup.
/// </summary>
public class PluginsStartupSeeder(
    IServiceProvider serviceProvider,
    ILogger<PluginsStartupSeeder> logger
) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PluginsDbContext>();

        logger.LogInformation("Applying pending Plugins migrations...");
        await context.Database.MigrateAsync(ct);

        logger.LogInformation("Plugins startup seeding complete ✅");
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
