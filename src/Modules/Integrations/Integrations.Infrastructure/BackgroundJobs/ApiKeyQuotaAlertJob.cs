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
    IApiKeyCounterStore counterStore,
    ILogger<ApiKeyQuotaAlertJob> logger,
    IRlsElevationScope? rlsElevation = null,
    TimeProvider? clock = null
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
        var now = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;

        // IgnoreQueryFilters: this job runs with no HttpContext. Once IntegrationsDbContext
        // applies the tenant global filter, this would otherwise only match TenantId == null
        // keys — silently skipping alerts for every real tenant's API keys.
        var activeKeys = await db.Set<ApiKey>()
            .IgnoreQueryFilters()
            .Where(k => !k.IsDeleted && k.RevokedAt == null)
            .AsNoTracking()
            .Select(k => new
            {
                k.Id,
                k.Name,
                k.TenantId,
                k.ExpiresAt,
                k.MonthlyQuota,
                k.QuotaResetDay,
                k.AlertThresholdPercent,
                k.NotifyOnExpiry,
                k.NotifyOnUnusualActivity,
            })
            .ToListAsync(ct);

        var lastHourStart = now.AddHours(-1);
        var baselineStartDate = DateOnly.FromDateTime(now.AddDays(-7));
        var todayDate = DateOnly.FromDateTime(now);

        foreach (var key in activeKeys)
        {
            // 1. Quota threshold alerts (existing behavior).
            if (key.MonthlyQuota is > 0)
            {
                try
                {
                    var window = ApiKeyQuotaWindow.Resolve(now, key.QuotaResetDay);
                    var monthKey = window.CacheKey(key.Id);

                    var cachedHits = await counterStore.GetAsync(monthKey, ct);
                    long currentHits =
                        cachedHits is >= 0
                            ? cachedHits.Value
                            : await db.Set<ApiKeyUsageLog>()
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

                    var usedPercent = (double)currentHits / key.MonthlyQuota.Value * 100;

                    if (usedPercent >= key.AlertThresholdPercent)
                    {
                        var alertDedupKey = $"quota:alert:sent:{key.Id}:{now:yyyyMMdd}";
                        var alreadySent = await cache.GetAsync<string>(alertDedupKey, ct);
                        if (alreadySent == null)
                        {
                            await cache.SetAsync(alertDedupKey, "true", TimeSpan.FromHours(25), ct);
                            logger.LogWarning(
                                "API key {KeyName} ({KeyId}) at {Percent:F1}% of monthly quota ({Current}/{Limit})",
                                key.Name,
                                key.Id,
                                usedPercent,
                                currentHits,
                                key.MonthlyQuota
                            );
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to check quota alert for key {KeyId}", key.Id);
                }
            }

            // 2. Expiration alerts (14d / 7d / 1d buckets) when NotifyOnExpiry is enabled.
            if (key.NotifyOnExpiry && key.ExpiresAt is DateTime expiresAt && expiresAt > now)
            {
                try
                {
                    var remaining = expiresAt - now;
                    int? bucketDays = remaining.TotalDays switch
                    {
                        <= 1.0 => 1,
                        <= 7.0 => 7,
                        <= 14.0 => 14,
                        _ => null,
                    };

                    if (bucketDays is int bucket)
                    {
                        var expiryDedupKey = $"alert:apikey:expiry:{key.Id:D}:{bucket}d";
                        var alreadySent = await cache.GetAsync<string>(expiryDedupKey, ct);
                        if (alreadySent == null)
                        {
                            await cache.SetAsync(expiryDedupKey, "true", TimeSpan.FromDays(15), ct);
                            logger.LogWarning(
                                "API key {KeyId} expires within {BucketDays} day(s).",
                                key.Id,
                                bucket
                            );
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to check expiry alert for key {KeyId}", key.Id);
                }
            }

            // 3. Unusual-activity anomaly alerts (error spike >25% min 20 req OR >=3x 7d hourly baseline).
            if (key.NotifyOnUnusualActivity)
            {
                try
                {
                    var anomalyDedupKey = $"alert:apikey:anomaly:{key.Id:D}";
                    var alreadySent = await cache.GetAsync<string>(anomalyDedupKey, ct);
                    if (alreadySent == null)
                    {
                        var lastHour = await db.Set<ApiKeyUsageLog>()
                            .IgnoreQueryFilters()
                            .AsNoTracking()
                            .Where(l =>
                                l.ApiKeyId == key.Id
                                && l.TenantId == key.TenantId
                                && l.RequestedAt >= lastHourStart
                                && l.RequestedAt <= now
                            )
                            .GroupBy(_ => 1)
                            .Select(g => new
                            {
                                Total = g.LongCount(),
                                Errors = g.LongCount(l => l.StatusCode >= 400),
                            })
                            .FirstOrDefaultAsync(ct);

                        if (lastHour is not null && lastHour.Total > 0)
                        {
                            var errorRate = (double)lastHour.Errors / lastHour.Total;
                            var highErrorSpike = lastHour.Total >= 20 && errorRate > 0.25;

                            var volumeSpike = false;
                            if (!highErrorSpike)
                            {
                                var baselineTotal = await db.Set<ApiKeyDailyStats>()
                                    .IgnoreQueryFilters()
                                    .AsNoTracking()
                                    .Where(s =>
                                        s.ApiKeyId == key.Id
                                        && s.TenantId == key.TenantId
                                        && s.Date >= baselineStartDate
                                        && s.Date < todayDate
                                    )
                                    .SumAsync(s => s.TotalHits, ct);

                                var hourlyBaseline = baselineTotal / (7.0 * 24.0);
                                volumeSpike =
                                    hourlyBaseline >= 1.0 && lastHour.Total >= hourlyBaseline * 3.0;
                            }

                            if (highErrorSpike || volumeSpike)
                            {
                                await cache.SetAsync(
                                    anomalyDedupKey,
                                    "true",
                                    TimeSpan.FromHours(6),
                                    ct
                                );
                                logger.LogWarning(
                                    "API key {KeyId} triggered unusual-activity alert (reason: {Reason}, lastHourRequests: {Requests}, errorRate: {ErrorRate:P1}).",
                                    key.Id,
                                    highErrorSpike ? "error_rate_spike" : "volume_spike",
                                    lastHour.Total,
                                    errorRate
                                );
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "Failed to check unusual-activity alert for key {KeyId}",
                        key.Id
                    );
                }
            }
        }
    }
}
