using Analytics.Domain.Entities;
using Core.Domain.Abstractions;

namespace Analytics.Domain.Interfaces;

/// <summary>
/// Repository over the daily operational projection. All queries run under the
/// AnalyticsDbContext global tenant filter (tenant-scoped automatically).
/// </summary>
public interface IAnalyticsDailyMetricRepository : IRepository<AnalyticsDailyMetric, Guid>
{
    /// <summary>
    /// Get the daily-metric bucket for the current tenant matching the event name
    /// and UTC day, or null when it has not been created yet. Used by the
    /// recorder to fold a new event into an existing bucket.
    /// </summary>
    Task<AnalyticsDailyMetric?> GetBucketAsync(
        string eventName,
        DateTime bucketDateUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get daily-metric buckets for the current tenant for an event name within an
    /// inclusive UTC date range, ordered by day ascending.
    /// </summary>
    Task<IReadOnlyList<AnalyticsDailyMetric>> GetRangeAsync(
        string eventName,
        DateTime fromDateUtc,
        DateTime toDateUtc,
        CancellationToken ct = default
    );
}
