using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Usage metering flush job — periodically flushes in-memory usage counters
/// to the database and optionally reports to Stripe for metered billing.
/// Runs every 15 minutes.
///
/// Supports both tenant-level and user-level counters.
/// Key format: "{tenantId}:{featureKey}" (tenant-level) or "{tenantId}:{userId}:{featureKey}" (user-level)
/// </summary>
public class UsageMeteringFlushJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<UsageMeteringFlushJob> _logger;
    private static readonly TimeSpan FlushInterval = TimeSpan.FromMinutes(15);

    // In-memory counter store (thread-safe)
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _counters = new();

    public UsageMeteringFlushJob(
        IServiceScopeFactory scopeFactory,
        ILogger<UsageMeteringFlushJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <summary>Record a tenant-level usage event (called from application code).</summary>
    public static void RecordUsage(Guid tenantId, string featureKey, long quantity = 1)
    {
        var key = $"{tenantId}:{featureKey}";
        _counters.AddOrUpdate(key, quantity, (_, existing) => existing + quantity);
    }

    /// <summary>Record a user-level usage event.</summary>
    public static void RecordUsage(Guid tenantId, Guid userId, string featureKey, long quantity = 1)
    {
        var key = $"{tenantId}:{userId}:{featureKey}";
        _counters.AddOrUpdate(key, quantity, (_, existing) => existing + quantity);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Usage metering flush job started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await FlushCountersAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Usage metering flush failed");
            }

            await Task.Delay(FlushInterval, stoppingToken);
        }
    }

    private async Task FlushCountersAsync(CancellationToken ct)
    {
        if (_counters.IsEmpty) return;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();

        var snapshot = new Dictionary<string, long>();

        // Atomically drain counters
        foreach (var key in _counters.Keys.ToList())
        {
            if (_counters.TryRemove(key, out var value))
                snapshot[key] = value;
        }

        if (snapshot.Count == 0) return;

        var now = DateTime.UtcNow;
        var periodStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        foreach (var (key, quantity) in snapshot)
        {
            var (tenantId, userId, featureKey) = ParseKey(key);
            if (tenantId == Guid.Empty) continue;

            // Upsert: find existing record for this period or create new
            var existing = await db.UsageRecords
                .FirstOrDefaultAsync(r =>
                    r.TenantId == tenantId &&
                    r.FeatureKey == featureKey &&
                    r.PeriodStart == periodStart &&
                    (userId == null ? r.UserId == null : r.UserId == userId), ct);

            if (existing != null)
            {
                existing.Quantity += quantity;
                existing.RecordedAt = now;
            }
            else
            {
                db.UsageRecords.Add(new UsageRecord
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    UserId = userId,
                    FeatureKey = featureKey,
                    Quantity = quantity,
                    PeriodStart = periodStart,
                    PeriodEnd = periodStart.AddMonths(1).AddSeconds(-1),
                    RecordedAt = now,
                });
            }
        }

        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Flushed {Count} usage counters to database", snapshot.Count);
    }

    /// <summary>
    /// Parse the counter key into components.
    /// Supports: "{tenantId}:{featureKey}" and "{tenantId}:{userId}:{featureKey}"
    /// </summary>
    private static (Guid TenantId, Guid? UserId, string FeatureKey) ParseKey(string key)
    {
        var parts = key.Split(':');

        if (parts.Length == 2 && Guid.TryParse(parts[0], out var tid2))
        {
            // Tenant-level: "{tenantId}:{featureKey}"
            return (tid2, null, parts[1]);
        }

        if (parts.Length == 3 && Guid.TryParse(parts[0], out var tid3))
        {
            // User-level: "{tenantId}:{userId}:{featureKey}"
            if (Guid.TryParse(parts[1], out var uid))
                return (tid3, uid, parts[2]);

            // Fallback: might be feature key with colon
            return (tid3, null, $"{parts[1]}:{parts[2]}");
        }

        // Could be a complex feature key with multiple colons
        if (parts.Length > 3 && Guid.TryParse(parts[0], out var tidN))
        {
            if (Guid.TryParse(parts[1], out var uidN))
                return (tidN, uidN, string.Join(':', parts[2..]));

            return (tidN, null, string.Join(':', parts[1..]));
        }

        return (Guid.Empty, null, string.Empty);
    }
}
