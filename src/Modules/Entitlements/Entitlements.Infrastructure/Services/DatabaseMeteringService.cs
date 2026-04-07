using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Database-backed metering service with in-memory write-through counters.
///
/// WRITE PATH (hot): IncrementAsync → ConcurrentDictionary (instant) → flushed to DB every 15 min
/// READ PATH: Queries UsageRecords table + adds unflushed in-memory delta for accuracy.
///
/// Supports both tenant-level (userId = null) and user-level metering.
/// </summary>
public class DatabaseMeteringService : IMeteringService
{
    private readonly EntitlementsDbContext _db;
    private readonly ILogger<DatabaseMeteringService> _logger;

    // Shared in-memory counters — same store as UsageMeteringFlushJob reads from.
    // Key format: "{tenantId}:{userId ?? "tenant"}:{featureKey}"
    private static readonly ConcurrentDictionary<string, long> _counters = new();

    public DatabaseMeteringService(
        EntitlementsDbContext db,
        ILogger<DatabaseMeteringService> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task RecordUsageAsync(
        Guid tenantId,
        Guid? userId,
        string featureKey,
        long quantity = 1,
        CancellationToken ct = default)
    {
        var key = BuildKey(tenantId, userId, featureKey);
        _counters.AddOrUpdate(key, quantity, (_, existing) => existing + quantity);

        // Also feed the flush job's counter store so it persists to DB
        if (userId.HasValue)
            UsageMeteringFlushJob.RecordUsage(tenantId, userId.Value, featureKey, quantity);
        else
            UsageMeteringFlushJob.RecordUsage(tenantId, featureKey, quantity);

        _logger.LogDebug(
            "Recorded usage: Tenant={TenantId}, User={UserId}, Feature={Feature}, Qty={Quantity}",
            tenantId, userId, featureKey, quantity);

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<long> GetCurrentUsageAsync(
        Guid tenantId,
        Guid? userId,
        string featureKey,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var periodStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        // Query persisted usage from DB
        var dbUsage = await _db.UsageRecords
            .AsNoTracking()
            .Where(r =>
                r.TenantId == tenantId &&
                r.FeatureKey == featureKey &&
                r.PeriodStart == periodStart &&
                (userId == null ? r.UserId == null : r.UserId == userId))
            .SumAsync(r => r.Quantity, ct);

        // Add unflushed in-memory delta
        var key = BuildKey(tenantId, userId, featureKey);
        var inMemoryDelta = _counters.GetValueOrDefault(key, 0);

        return dbUsage + inMemoryDelta;
    }

    /// <inheritdoc />
    public async Task<MeteringPeriodUsage> GetPeriodUsageAsync(
        Guid tenantId,
        Guid? userId,
        string featureKey,
        DateTime periodStart,
        DateTime periodEnd,
        CancellationToken ct = default)
    {
        var records = await _db.UsageRecords
            .AsNoTracking()
            .Where(r =>
                r.TenantId == tenantId &&
                r.FeatureKey == featureKey &&
                r.PeriodStart >= periodStart &&
                r.PeriodEnd <= periodEnd &&
                (userId == null ? r.UserId == null : r.UserId == userId))
            .ToListAsync(ct);

        var totalQuantity = records.Sum(r => r.Quantity);
        var dataPointCount = records.Count;

        // If querying current period, include unflushed counters
        var now = DateTime.UtcNow;
        var currentPeriodStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        if (periodStart <= currentPeriodStart && periodEnd >= now)
        {
            var key = BuildKey(tenantId, userId, featureKey);
            totalQuantity += _counters.GetValueOrDefault(key, 0);
        }

        return new MeteringPeriodUsage(
            featureKey,
            totalQuantity,
            periodStart,
            periodEnd,
            dataPointCount);
    }

    /// <inheritdoc />
    public Task ResetPeriodAsync(
        Guid tenantId,
        Guid? userId,
        string featureKey,
        CancellationToken ct = default)
    {
        // Clear in-memory counter
        var key = BuildKey(tenantId, userId, featureKey);
        _counters.TryRemove(key, out _);

        _logger.LogInformation(
            "Reset metering period: Tenant={TenantId}, User={UserId}, Feature={Feature}",
            tenantId, userId, featureKey);

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FeatureUsageSummary>> GetUsageSummaryAsync(
        Guid tenantId,
        Guid? userId,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var periodStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        // Get all usage records for current period
        var records = await _db.UsageRecords
            .AsNoTracking()
            .Where(r =>
                r.TenantId == tenantId &&
                r.PeriodStart == periodStart &&
                (userId == null ? r.UserId == null : r.UserId == userId))
            .GroupBy(r => r.FeatureKey)
            .Select(g => new
            {
                FeatureKey = g.Key,
                TotalQuantity = g.Sum(r => r.Quantity),
            })
            .ToListAsync(ct);

        var summaries = new List<FeatureUsageSummary>();

        foreach (var record in records)
        {
            // Add unflushed in-memory delta
            var key = BuildKey(tenantId, userId, record.FeatureKey);
            var inMemoryDelta = _counters.GetValueOrDefault(key, 0);
            var totalUsage = record.TotalQuantity + inMemoryDelta;

            summaries.Add(new FeatureUsageSummary(
                FeatureKey: record.FeatureKey,
                CurrentUsage: totalUsage,
                Limit: -1, // Limit resolution is done by IUserFeatureChecker, not metering
                PercentUsed: 0, // Cannot compute without limit
                Unit: "count"));
        }

        // Also check in-memory counters for features not yet flushed to DB
        var prefix = userId.HasValue
            ? $"{tenantId}:{userId}:"
            : $"{tenantId}:tenant:";

        foreach (var kvp in _counters)
        {
            if (kvp.Key.StartsWith(prefix) && summaries.All(s => !kvp.Key.EndsWith($":{s.FeatureKey}")))
            {
                var featureKey = kvp.Key[(prefix.Length)..];
                summaries.Add(new FeatureUsageSummary(
                    FeatureKey: featureKey,
                    CurrentUsage: kvp.Value,
                    Limit: -1,
                    PercentUsed: 0,
                    Unit: "count"));
            }
        }

        return summaries.AsReadOnly();
    }

    /// <summary>
    /// Build a unique counter key for the in-memory dictionary.
    /// </summary>
    private static string BuildKey(Guid tenantId, Guid? userId, string featureKey)
        => $"{tenantId}:{userId?.ToString() ?? "tenant"}:{featureKey}";
}
