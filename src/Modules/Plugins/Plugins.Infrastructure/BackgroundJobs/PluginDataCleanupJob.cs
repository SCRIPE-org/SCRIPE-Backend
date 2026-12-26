using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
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
    ILogger<PluginDataCleanupJob> logger,
    IRlsElevationScope? rlsElevation = null
) : IAutoRegisteredJob
{
    public string JobId => "plugins-data-cleanup";
    public string CronExpression => "0 4 * * *";

    public async Task ExecuteAsync(CancellationToken ct)
    {
        using var rlsScope =
            rlsElevation?.Begin(
                RlsElevationReason.BackgroundJob,
                "PluginDataCleanupJob cross-tenant orphaned plugin data cleanup"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "PluginDataCleanupJob cross-tenant orphaned plugin data cleanup",
                logger
            );
        // IgnoreQueryFilters on both queries: this job runs with no HttpContext, so
        // PluginsDbContext's tenant global filter would otherwise only match TenantId == null
        // rows. Without it, installationIds would collapse to a near-empty set, and EVERY real
        // tenant's PluginDataStore rows would be misidentified as orphaned and deleted here —
        // this was an active data-loss bug, not just a silently skipped cleanup.
        // Parent installation IDs intentionally include soft-deleted installations so recoverable
        // tenant data stores are never purged until the installation row is physically removed.
        var installationIds = await context
            .PluginInstallations.IgnoreQueryFilters()
            .Select(x => x.Id)
            .ToListAsync(ct);

        var orphanedData = await context
            .PluginDataStores.IgnoreQueryFilters()
            .Where(d => !d.IsDeleted && !installationIds.Contains(d.PluginInstallationId))
            .ToListAsync(ct);

        if (orphanedData.Count > 0)
        {
            context.PluginDataStores.RemoveRange(orphanedData);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Cleaned up {Count} orphaned plugin data entries",
                orphanedData.Count
            );
        }
    }
}
