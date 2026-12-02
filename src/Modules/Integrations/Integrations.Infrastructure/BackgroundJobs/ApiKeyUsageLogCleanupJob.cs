using Core.Infrastructure.BackgroundJobs;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Integrations.Infrastructure.BackgroundJobs;

/// <summary>
/// Purges ApiKeyUsageLogs older than 30 days (ring-buffer enforcement).
/// Also purges ApiKeyDailyStats older than 90 days.
/// Default: daily at 02:00 UTC.
/// </summary>
[JobOwnership("Integrations")]
public class ApiKeyUsageLogCleanupJob(
    IntegrationsDbContext db,
    ILogger<ApiKeyUsageLogCleanupJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "integrations-usage-log-cleanup";
    public string CronExpression => "0 2 * * *"; // 02:00 UTC daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var logCutoff = DateTime.UtcNow.AddDays(-30);
        var statsCutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90));

        var logsDeleted = await db.Set<ApiKeyUsageLog>()
            .Where(l => l.RequestedAt < logCutoff)
            .ExecuteDeleteAsync(ct);

        var statsDeleted = await db.Set<ApiKeyDailyStats>()
            .Where(s => s.Date < statsCutoff)
            .ExecuteDeleteAsync(ct);

        logger.LogInformation(
            "ApiKey log cleanup: deleted {Logs} usage logs and {Stats} daily stats",
            logsDeleted,
            statsDeleted
        );
    }
}
