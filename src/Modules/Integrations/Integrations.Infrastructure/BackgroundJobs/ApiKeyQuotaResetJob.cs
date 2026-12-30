using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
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
    ILogger<ApiKeyQuotaResetJob> logger,
    IRlsElevationScope? rlsElevation = null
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
        var today = DateTime.UtcNow.Day;

        // IgnoreQueryFilters: this job runs with no HttpContext. Once IntegrationsDbContext
        // applies the tenant global filter, this would otherwise only match TenantId == null
        // keys — silently skipping quota resets for every real tenant's API keys.
        var keysToReset = await db.Set<ApiKey>()
            .IgnoreQueryFilters()
            .Where(k =>
                !k.IsDeleted
                && k.RevokedAt == null
                && k.MonthlyQuota != null
                && k.QuotaResetDay == today
            )
            .AsNoTracking()
            .Select(k => k.Id)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var keyId in keysToReset)
        {
            var monthKey = $"quota:apikey:{keyId}:{now.Year}:{now.Month}";
            await cache.RemoveAsync(monthKey, ct);
        }

        logger.LogInformation(
            "ApiKey quota reset: reset counters for {Count} keys",
            keysToReset.Count
        );
    }
}
