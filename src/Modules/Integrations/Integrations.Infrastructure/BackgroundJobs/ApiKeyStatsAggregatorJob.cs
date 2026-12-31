using System.Globalization;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Integrations.Infrastructure.BackgroundJobs;

/// <summary>
/// Syncs Redis counters → ApiKey.TotalHits/TotalSuccessHits/TotalFailureHits.
/// Also aggregates hourly logs into ApiKeyDailyStats.
/// Default: every minute in dev; configurable via appsettings.json per-job override.
/// </summary>
[JobOwnership("Integrations")]
public class ApiKeyStatsAggregatorJob(
    IntegrationsDbContext db,
    ICacheService cache,
    ILogger<ApiKeyStatsAggregatorJob> logger,
    IRlsElevationScope? rlsElevation = null
) : IAutoRegisteredJob
{
    public string JobId => "integrations-stats-aggregator";
    public string CronExpression => "* * * * *"; // every minute

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var _ = rlsElevation?.Begin(
            RlsElevationReason.BackgroundJob,
            "ApiKeyStatsAggregatorJob cross-tenant API key stats aggregation"
        );
        // IgnoreQueryFilters: this job runs with no HttpContext. Once IntegrationsDbContext
        // applies the tenant global filter, this would otherwise only match TenantId == null
        // keys — silently skipping stats aggregation for every real tenant's API keys.
        var keys = await db.Set<ApiKey>()
            .IgnoreQueryFilters()
            .Where(k => !k.IsDeleted && k.RevokedAt == null)
            .AsNoTracking()
            .Select(k => new
            {
                k.Id,
                k.TenantId,
                k.TotalHits,
                k.TotalSuccessHits,
                k.TotalFailureHits,
            })
            .ToListAsync(ct);

        foreach (var keyRef in keys)
        {
            try
            {
                var id = keyRef.Id;
                var now = DateTime.UtcNow;

                // Read Redis counters
                var totalHitsKey = $"hits:apikey:{id}:total";
                var successHitsKey = $"hits:apikey:{id}:success";
                var failureHitsKey = $"hits:apikey:{id}:failure";

                // cache.GetAsync accepts `where T : class`. Since long is not a class, we fetch as string and parse.
                var totalHitsStr = await cache.GetAsync<string>(totalHitsKey, ct);
                var successHitsStr = await cache.GetAsync<string>(successHitsKey, ct);
                var failureHitsStr = await cache.GetAsync<string>(failureHitsKey, ct);

                var totalHits = ParseCounter(totalHitsStr, keyRef.TotalHits);
                var successHits = ParseCounter(successHitsStr, keyRef.TotalSuccessHits);
                var failureHits = ParseCounter(failureHitsStr, keyRef.TotalFailureHits);

                if (totalHits == 0)
                    continue;

                if (
                    totalHits == keyRef.TotalHits
                    && successHits == keyRef.TotalSuccessHits
                    && failureHits == keyRef.TotalFailureHits
                )
                {
                    continue;
                }

                // Update ApiKey counters. IgnoreQueryFilters: even filtering by a known Id, the
                // tenant global filter would silently match 0 rows for a real tenant's key once
                // the filter is enabled on this context (no HttpContext in this job).
                await db.Set<ApiKey>()
                    .IgnoreQueryFilters()
                    .Where(k => k.Id == id)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(k => k.TotalHits, totalHits)
                                .SetProperty(k => k.TotalSuccessHits, successHits)
                                .SetProperty(k => k.TotalFailureHits, failureHits),
                        ct
                    );

                // Upsert today's DailyStats from UsageLogs
                var today = DateOnly.FromDateTime(now);
                var dayStart = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
                var dayEnd = dayStart.AddDays(1);

                var dayStats = await db.Set<ApiKeyUsageLog>()
                    .IgnoreQueryFilters()
                    .Where(l =>
                        l.ApiKeyId == id && l.RequestedAt >= dayStart && l.RequestedAt < dayEnd
                    )
                    .GroupBy(_ => 1)
                    .Select(g => new
                    {
                        Total = g.LongCount(),
                        Success = g.LongCount(l => l.StatusCode >= 200 && l.StatusCode < 300),
                        Failure = g.LongCount(l => l.StatusCode >= 400),
                        AvgMs = g.Any() ? g.Average(l => (double)l.ResponseTimeMs) : 0.0,
                    })
                    .FirstOrDefaultAsync(ct);

                if (dayStats == null)
                    continue;

                var existing = await db.Set<ApiKeyDailyStats>()
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(s => s.ApiKeyId == id && s.Date == today, ct);

                if (existing == null)
                {
                    db.Set<ApiKeyDailyStats>()
                        .Add(
                            new ApiKeyDailyStats
                            {
                                Id = Guid.NewGuid(),
                                ApiKeyId = id,
                                TenantId = keyRef.TenantId,
                                Date = today,
                                TotalHits = dayStats.Total,
                                SuccessHits = dayStats.Success,
                                FailureHits = dayStats.Failure,
                                AvgResponseTimeMs = Math.Round(dayStats.AvgMs, 2),
                            }
                        );
                }
                else
                {
                    existing.TotalHits = dayStats.Total;
                    existing.SuccessHits = dayStats.Success;
                    existing.FailureHits = dayStats.Failure;
                    existing.AvgResponseTimeMs = Math.Round(dayStats.AvgMs, 2);
                }

                await db.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to aggregate stats for API key {KeyId}", keyRef.Id);
            }
        }
    }

    private static long ParseCounter(string? value, long fallback) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
        && parsed >= 0
            ? parsed
            : fallback;
}
