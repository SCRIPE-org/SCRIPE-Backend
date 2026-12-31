using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using Integrations.Domain.Entities;
using Integrations.Domain.Services;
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
    IApiKeyCounterStore counterStore,
    ILogger<ApiKeyQuotaResetJob> logger,
    IRlsElevationScope? rlsElevation = null,
    TimeProvider? clock = null
) : IAutoRegisteredJob
{
    public string JobId => "integrations-quota-reset";
    public string CronExpression => "0 0 * * *"; // midnight UTC daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var rlsScope =
            rlsElevation?.Begin(
                RlsElevationReason.BackgroundJob,
                "ApiKeyQuotaResetJob cross-tenant API key quota reset"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "ApiKeyQuotaResetJob cross-tenant API key quota reset",
                logger
            );
        var now = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;
        var today = now.Day;

        // IgnoreQueryFilters: this job runs with no HttpContext. Once IntegrationsDbContext
        // applies the tenant global filter, this would otherwise only match TenantId == null
        // keys — silently skipping quota resets for every real tenant's API keys.
        var keysToReset = await db.Set<ApiKey>()
            .IgnoreQueryFilters()
            .Where(k =>
                !k.IsDeleted
                && k.RevokedAt == null
                && k.MonthlyQuota != null
                && (
                    k.QuotaResetDay == today
                    || (today == 1 && k.QuotaResetDay < 1)
                    || (today == 28 && k.QuotaResetDay > 28)
                )
            )
            .AsNoTracking()
            .Select(k => new { k.Id, k.QuotaResetDay })
            .ToListAsync(ct);

        foreach (var key in keysToReset)
        {
            // Clear only the superseded cycle key. The active cycle uses a distinct CycleStartUtc bucket.
            var window = ApiKeyQuotaWindow.Resolve(now, key.QuotaResetDay);
            await counterStore.RemoveAsync(window.PreviousCycleCacheKey(key.Id), ct);
        }

        logger.LogInformation(
            "ApiKey quota reset: evicted previous-cycle counters for {Count} keys",
            keysToReset.Count
        );
    }
}
