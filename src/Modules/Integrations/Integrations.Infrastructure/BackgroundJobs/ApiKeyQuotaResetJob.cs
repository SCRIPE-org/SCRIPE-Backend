using Core.Infrastructure.BackgroundJobs;
using Core.Application.Abstractions;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Integrations.Infrastructure.BackgroundJobs;

/// <summary>
/// Resets the monthly quota Redis counter for keys whose QuotaResetDay matches today.
/// Default: daily at midnight UTC.
/// </summary>
[JobOwnership("Integrations")]
public class ApiKeyQuotaResetJob(
    IntegrationsDbContext db,
    ICacheService cache,
    ILogger<ApiKeyQuotaResetJob> logger) : IAutoRegisteredJob
{
    public string JobId => "integrations-quota-reset";
    public string CronExpression => "0 0 * * *"; // midnight UTC daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var today = DateTime.UtcNow.Day;

        var keysToReset = await db.Set<ApiKey>()
            .Where(k => !k.IsDeleted && k.RevokedAt == null && k.MonthlyQuota != null && k.QuotaResetDay == today)
            .AsNoTracking()
            .Select(k => k.Id)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var keyId in keysToReset)
        {
            var monthKey = $"quota:apikey:{keyId}:{now.Year}:{now.Month}";
            await cache.RemoveAsync(monthKey, ct);
        }

        logger.LogInformation("ApiKey quota reset: reset counters for {Count} keys", keysToReset.Count);
    }
}
