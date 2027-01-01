using Integrations.Domain.Entities;

namespace Integrations.Domain.Interfaces;

/// <summary>
/// Read and telemetry query operations for <see cref="ApiKey"/> aggregates and logs,
/// abstracting EF Core persistence details away from the Application layer.
/// </summary>
public interface IApiKeyReadRepository
{
    /// <summary>Gets a paginated list of tenant API keys ordered newest-first.</summary>
    Task<(IReadOnlyList<ApiKey> Items, int TotalCount)> GetPagedByTenantAsync(
        Guid tenantId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>Gets an API key including recent scope-change logs.</summary>
    Task<ApiKey?> GetByIdWithScopeChangesAsync(Guid id, CancellationToken ct = default);

    /// <summary>Gets an API key including daily aggregate statistics.</summary>
    Task<ApiKey?> GetByIdWithDailyStatsAsync(Guid id, CancellationToken ct = default);

    /// <summary>Counts API key usage log entries within the given UTC window.</summary>
    Task<long> CountUsageInRangeAsync(
        Guid apiKeyId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    );

    /// <summary>Counts non-429 API key usage log entries within the given UTC quota window.</summary>
    Task<long> CountNonBlockedUsageInRangeAsync(
        Guid apiKeyId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        CancellationToken ct = default
    ) => CountUsageInRangeAsync(apiKeyId, startUtc, endUtcExclusive, ct);

    /// <summary>Counts rate-limited (HTTP 429) usage log entries directly in the database.</summary>
    Task<long> CountBlockedUsageAsync(Guid apiKeyId, CancellationToken ct = default);

    /// <summary>Gets a filtered and sorted page of API key usage log entries.</summary>
    Task<(IReadOnlyList<ApiKeyUsageLog> Items, int TotalCount)> GetUsageLogsPagedAsync(
        Guid apiKeyId,
        string? endpointFilter,
        string? methodFilter,
        int? statusCodeFilter,
        DateTime? startDate,
        DateTime? endDate,
        string? sortBy,
        bool sortDesc,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>Gets untracked usage logs within the specified date window.</summary>
    Task<IReadOnlyList<ApiKeyUsageLog>> GetUsageLogsInRangeAsync(
        Guid apiKeyId,
        DateTime startDate,
        DateTime endDate,
        CancellationToken ct = default
    );

    /// <summary>Gets untracked daily stats within the specified date window ordered chronologically.</summary>
    Task<IReadOnlyList<ApiKeyDailyStats>> GetDailyStatsInRangeAsync(
        Guid apiKeyId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    );

    /// <summary>Gets all usage logs associated with an API key for deletion cleanup.</summary>
    Task<IReadOnlyList<ApiKeyUsageLog>> GetAllUsageLogsForKeyAsync(
        Guid apiKeyId,
        CancellationToken ct = default
    );

    /// <summary>Gets all daily stats associated with an API key for deletion cleanup.</summary>
    Task<IReadOnlyList<ApiKeyDailyStats>> GetAllDailyStatsForKeyAsync(
        Guid apiKeyId,
        CancellationToken ct = default
    );

    /// <summary>Gets all scope-change logs associated with an API key for deletion cleanup.</summary>
    Task<IReadOnlyList<ApiKeyScopeChangeLog>> GetAllScopeChangesForKeyAsync(
        Guid apiKeyId,
        CancellationToken ct = default
    );
}
