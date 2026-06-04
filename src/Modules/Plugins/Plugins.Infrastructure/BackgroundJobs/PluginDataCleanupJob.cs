using Core.Infrastructure.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Plugins.Domain.Enums;
using Plugins.Infrastructure.Persistence;

namespace Plugins.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily background job that removes orphaned plugin data store entries
/// belonging to installations that no longer exist. Runs at 4:00 AM UTC.
/// </summary>
public class PluginDataCleanupJob(
    PluginsDbContext context,
    ILogger<PluginDataCleanupJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "plugins-data-cleanup";
    public string CronExpression => "0 4 * * *";

    public async Task ExecuteAsync(CancellationToken ct)
    {
        // Find all installation IDs that no longer exist (orphaned data)
        var installationIds = await context.PluginInstallations
            .Select(x => x.Id)
            .ToListAsync(ct);

        var orphanedData = await context.PluginDataStores
            .Where(d => !installationIds.Contains(d.PluginInstallationId))
            .ToListAsync(ct);

        if (orphanedData.Count > 0)
        {
            context.PluginDataStores.RemoveRange(orphanedData);
            await context.SaveChangesAsync(ct);
            logger.LogInformation("Cleaned up {Count} orphaned plugin data entries", orphanedData.Count);
        }
    }
}
