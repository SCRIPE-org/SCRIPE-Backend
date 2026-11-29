using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for AnalyticsSnapshot — pre-computed monthly analytics.
/// </summary>
public interface IAnalyticsSnapshotRepository
{
    /// <summary>Get snapshots for a specific tenant within a date range.</summary>
    Task<IReadOnlyList<AnalyticsSnapshot>> GetByTenantAsync(
        Guid tenantId,
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get platform-wide aggregate snapshots (TenantId = Guid.Empty).</summary>
    Task<IReadOnlyList<AnalyticsSnapshot>> GetPlatformAggregatesAsync(
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get the latest snapshot for a tenant (most recent month).</summary>
    /// <summary>Get the latest snapshot for a tenant (most recent month).</summary>
    Task<AnalyticsSnapshot?> GetLatestForTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Upsert a snapshot (insert or update by TenantId + Month).</summary>
    Task UpsertAsync(AnalyticsSnapshot snapshot, CancellationToken cancellationToken = default);

    /// <summary>Batch upsert multiple snapshots in a single transaction.</summary>
    Task UpsertBatchAsync(
        IEnumerable<AnalyticsSnapshot> snapshots,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Get cohort data: all snapshots grouped by tenant's first subscription month.
    /// Used for retention cohort analysis.
    /// </summary>
    Task<IReadOnlyList<AnalyticsSnapshot>> GetCohortDataAsync(
        DateTime cohortStart,
        DateTime cohortEnd,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Get all tenant snapshots for the latest computed month (for health score dashboard).
    /// Excludes the platform aggregate row.
    /// </summary>
    Task<(IReadOnlyList<AnalyticsSnapshot> Items, int TotalCount)> GetLatestSnapshotsPagedAsync(
        int page,
        int pageSize,
        string? sortBy,
        bool sortDesc,
        decimal? minHealthScore,
        decimal? maxHealthScore,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get all distinct tenant IDs that have snapshots.</summary>
    Task<IReadOnlyList<Guid>> GetTrackedTenantIdsAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>Delete snapshots older than a given date (retention policy).</summary>
    Task<int> DeleteOlderThanAsync(DateTime cutoff, CancellationToken cancellationToken = default);
}
