namespace Core.Application.Abstractions;

/// <summary>
/// Core abstraction for resolving tenant activity signals (login counts, user counts)
/// without requiring a direct dependency on Identity.Domain.
///
/// Used by Entitlements analytics (AnalyticsSnapshotJob, TenantHealthScoreJob)
/// to compute activity metrics for tenant health scoring.
///
/// Implementation lives in Identity.Infrastructure where audit logs and customer accounts are accessible.
/// Same pattern as ITenantInfoResolver.
/// </summary>
public interface ITenantActivityResolver
{
    /// <summary>Get activity signals for a single tenant within a date range.</summary>
    Task<TenantActivityInfo> GetActivityAsync(
        Guid tenantId,
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
    );

    /// <summary>Batch: get activity signals for multiple tenants in one query.</summary>
    Task<Dictionary<Guid, TenantActivityInfo>> GetActivityBatchAsync(
        IEnumerable<Guid> tenantIds,
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Lightweight tenant activity record for cross-module analytics.
/// Contains only aggregate counts — no PII or raw log data.
/// </summary>
public record TenantActivityInfo(
    /// <summary>Number of operational user logins during the period.</summary>
    int UserLoginCount,
    /// <summary>Number of customer account logins during the period.</summary>
    int CustomerAccountLoginCount,
    /// <summary>Distinct login IDs across both account families during the period.</summary>
    int ActiveUserCount,
    /// <summary>Registered customer accounts at time of query, excluding deleted accounts.</summary>
    int TotalUserCount,
    /// <summary>Audit log entries (API calls) during the period.</summary>
    int ApiCallCount
)
{
    /// <summary>Empty activity record (all zeros).</summary>
    public static TenantActivityInfo Empty => new(0, 0, 0, 0, 0);
}
