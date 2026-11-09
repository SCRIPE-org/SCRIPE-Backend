using Analytics.Domain.Entities;
using Analytics.Domain.Interfaces;
using Analytics.Infrastructure.Persistence;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Analytics.Infrastructure.Persistence.Repositories;

/// <summary>
/// Daily operational projection repository. Queries run under the
/// AnalyticsDbContext global tenant filter (tenant-scoped automatically).
/// </summary>
public class AnalyticsDailyMetricRepository
    : Repository<AnalyticsDailyMetric, Guid>,
        IAnalyticsDailyMetricRepository
{
    public AnalyticsDailyMetricRepository(AnalyticsDbContext context)
        : base(context) { }

    public async Task<AnalyticsDailyMetric?> GetBucketAsync(
        string eventName,
        DateTime bucketDateUtc,
        CancellationToken ct = default
    )
    {
        // Tracked (not AsNoTracking): the recorder mutates and re-saves this row.
        return await AsQueryable()
            .FirstOrDefaultAsync(
                e => e.EventName == eventName && e.BucketDateUtc == bucketDateUtc,
                ct
            );
    }

    public async Task<IReadOnlyList<AnalyticsDailyMetric>> GetRangeAsync(
        string eventName,
        DateTime fromDateUtc,
        DateTime toDateUtc,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(e =>
                e.EventName == eventName
                && e.BucketDateUtc >= fromDateUtc
                && e.BucketDateUtc <= toDateUtc
            )
            .OrderBy(e => e.BucketDateUtc)
            .ToListAsync(ct);
    }
}
