using Integrations.Domain.Entities;

namespace Integrations.Domain.Interfaces;

/// <summary>Per-key, per-day rollup computed directly from <see cref="ApiKeyUsageLog"/>.</summary>
public sealed record ApiKeyUsageDayAggregate(
    Guid ApiKeyId,
    DateOnly Date,
    long Total,
    long Success,
    long Errors,
    double AvgLatencyMs
);

/// <summary>
/// Read-only, tenant-scoped analytics repository for API key dashboard summaries and insights.
/// All queries execute with <c>AsNoTracking()</c> and enforce explicit tenant isolation.
/// </summary>
public interface IApiKeyInsightsRepository
{
    /// <summary>Returns all non-deleted API keys for <paramref name="tenantId"/>, optionally filtered by <paramref name="environment"/>.</summary>
    Task<IReadOnlyList<ApiKey>> GetTenantKeysAsync(
        Guid tenantId,
        ApiKeyEnvironment? environment,
        CancellationToken ct = default
    );

    /// <summary>Returns daily aggregate rows for the specified keys within <paramref name="startDate"/>..<paramref name="endDate"/> inclusive.</summary>
    Task<IReadOnlyList<ApiKeyDailyStats>> GetDailyStatsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> keyIds,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    );

    /// <summary>Returns live usage log aggregates grouped by key and UTC day over [<paramref name="startUtc"/>, <paramref name="endUtcExclusive"/>).</summary>
    Task<IReadOnlyList<ApiKeyUsageDayAggregate>> GetUsageAggregatesByDayAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> keyIds,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    );

    /// <summary>Returns non-429 usage log counts grouped by API key over [<paramref name="startUtc"/>, <paramref name="endUtcExclusive"/>).</summary>
    Task<IReadOnlyDictionary<Guid, long>> GetNonBlockedUsageCountsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> keyIds,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    );

    /// <summary>Returns a single non-deleted API key owned by <paramref name="tenantId"/>.</summary>
    Task<ApiKey?> GetKeyByIdAsync(Guid tenantId, Guid keyId, CancellationToken ct = default);

    /// <summary>Returns the most recent usage log entries for a single tenant-owned API key.</summary>
    Task<IReadOnlyList<ApiKeyUsageLog>> GetRecentUsageLogsAsync(
        Guid tenantId,
        Guid keyId,
        int take,
        CancellationToken ct = default
    );

    /// <summary>Returns the most recent scope-change log entries for a single tenant-owned API key.</summary>
    Task<IReadOnlyList<ApiKeyScopeChangeLog>> GetScopeChangesAsync(
        Guid tenantId,
        Guid keyId,
        int take,
        CancellationToken ct = default
    );

    /// <summary>Counts non-429 usage logs for one key over [<paramref name="startUtc"/>, <paramref name="endUtcExclusive"/>).</summary>
    Task<long> GetNonBlockedUsageCountAsync(
        Guid tenantId,
        Guid keyId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    );

    /// <summary>Counts HTTP 429 usage logs for one key over [<paramref name="startUtc"/>, <paramref name="endUtcExclusive"/>).</summary>
    Task<long> GetBlockedUsageCountAsync(
        Guid tenantId,
        Guid keyId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    );
}
