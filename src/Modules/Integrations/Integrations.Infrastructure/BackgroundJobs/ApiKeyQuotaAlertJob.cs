using System.Globalization;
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
/// Sends quota alert emails when usage >= AlertThresholdPercent of MonthlyQuota.
/// Deduplicates: max 1 alert per key per day (Redis dedup key).
/// Default: hourly.
/// </summary>
[JobOwnership("Integrations")]
public class ApiKeyQuotaAlertJob(
    IntegrationsDbContext db,
    ICacheService cache,
    ILogger<ApiKeyQuotaAlertJob> logger,
    IRlsElevationScope? rlsElevation = null
) : IAutoRegisteredJob
{
    public string JobId => "integrations-quota-alert";
    public string CronExpression => "0 * * * *"; // hourly

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var rlsScope =
            rlsElevation?.Begin(
                RlsElevationReason.BackgroundJob,
                "ApiKeyQuotaAlertJob cross-tenant API key quota alerts"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "ApiKeyQuotaAlertJob cross-tenant API key quota alerts",
                logger
            );
        var now = DateTime.UtcNow;

        // IgnoreQueryFilters: this job runs with no HttpContext. Once IntegrationsDbContext
        // applies the tenant global filter, this would otherwise only match TenantId == null
        // keys — silently skipping quota alerts for every real tenant's API keys.
        var keysWithQuota = await db.Set<ApiKey>()
            .IgnoreQueryFilters()
            .Where(k => !k.IsDeleted && k.RevokedAt == null && k.MonthlyQuota != null)
            .AsNoTracking()
            .Select(k => new
            {
                k.Id,
                k.Name,
                k.TenantId,
                k.MonthlyQuota,
                k.QuotaResetDay,
                k.AlertThresholdPercent,
            })
            .ToListAsync(ct);

        foreach (var key in keysWithQuota)
        {
            try
            {
                if (key.MonthlyQuota is not > 0)
                    continue;

                var window = ApiKeyQuotaWindow.Resolve(now, key.QuotaResetDay);
                var monthKey = window.CacheKey(key.Id);

                var cachedLong = await cache.GetLongAsync(monthKey, ct);
                long currentHits;
                if (cachedLong is >= 0)
                {
                    currentHits = cachedLong.Value;
                }
                else
                {
                    var currentHitsStr = await cache.GetAsync<string>(monthKey, ct);
                    if (
                        long.TryParse(
                            currentHitsStr,
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out var parsed
                        ) && parsed >= 0
                    )
                    {
                        currentHits = parsed;
                    }
                    else
                    {
                        currentHits = await db.Set<ApiKeyUsageLog>()
                            .IgnoreQueryFilters()
                            .AsNoTracking()
                            .Where(l =>
                                l.ApiKeyId == key.Id
                                && l.TenantId == key.TenantId
                                && l.RequestedAt >= window.CycleStartUtc
                                && l.RequestedAt < window.CycleEndUtc
                                && l.StatusCode != 429
                            )
                            .CountAsync(ct);
                    }
                }

                var usedPercent = (double)currentHits / key.MonthlyQuota.Value * 100;

                if (usedPercent < key.AlertThresholdPercent)
                    continue;

                // Dedup: one alert per day (using string for class constraint)
                var alertDedupKey = $"quota:alert:sent:{key.Id}:{now:yyyyMMdd}";
                var alreadySent = await cache.GetAsync<string>(alertDedupKey, ct);
                if (alreadySent != null)
                    continue;

                // Mark as sent (expires at end of day)
                await cache.SetAsync(alertDedupKey, "true", TimeSpan.FromHours(25), ct);

                logger.LogWarning(
                    "API key {KeyName} ({KeyId}) at {Percent:F1}% of monthly quota ({Current}/{Limit})",
                    key.Name,
                    key.Id,
                    usedPercent,
                    currentHits,
                    key.MonthlyQuota
                );

                // Deduped email alerts logic can be integrated when communication event bus is fully complete.
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to check quota alert for key {KeyId}", key.Id);
            }
        }
    }
}
