using Core.Domain.Entities;
using Core.Domain.Enums;

namespace Core.Domain.Abstractions;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling webhook repository actions.
/// </summary>
public interface IWebhookRepository
{
    // ─── Subscriptions ────────────────────────────────────────────────

    /// <summary>
    /// Get a single subscription by ID, filtered to the ambient tenant context.
    /// </summary>
    Task<WebhookSubscription?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get a single subscription by ID, bypassing the ambient tenant filter. For background-job
    /// callers only (e.g. the retry queue), which run with no HttpContext/CurrentTenantId — the
    /// ordinary GetByIdAsync would silently collapse to "TenantId == null" and never find a
    /// real tenant's subscription.
    /// </summary>
    Task<WebhookSubscription?> GetByIdIgnoreFiltersAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get all active subscriptions that listen for a specific event type.
    /// Used by the delivery service to fan-out events.
    /// </summary>
    Task<List<WebhookSubscription>> GetActiveByEventAsync(
        string eventType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a paginated list of subscriptions with optional search, status, environment filter, and tenant scope.
    /// Pass scopeTenantId=null for Super User (see all), or a specific Guid for tenant visibility.
    /// </summary>
    Task<(IReadOnlyList<WebhookSubscription> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        Guid? scopeTenantId = null,
        CancellationToken ct = default,
        WebhookEnvironment? environment = null
    );

    /// <summary>
    /// Add a new subscription.
    /// </summary>
    Task AddAsync(WebhookSubscription subscription, CancellationToken ct = default);

    /// <summary>
    /// Update an existing subscription.
    /// </summary>
    Task UpdateAsync(WebhookSubscription subscription, CancellationToken ct = default);

    /// <summary>
    /// Update ONLY non-stats fields (ConsecutiveFailures, LastDeliveryAt, LastDeliveryStatus, IsActive).
    /// Use this after atomic stat increments to avoid overwriting TotalDeliveries/SuccessfulDeliveries/FailedDeliveries.
    /// </summary>
    Task UpdateSubscriptionStatusAsync(
        WebhookSubscription subscription,
        CancellationToken ct = default
    );

    /// <summary>
    /// Hard-delete a subscription (cascades to delivery logs).
    /// </summary>
    Task DeleteAsync(WebhookSubscription subscription, CancellationToken ct = default);

    /// <summary>
    /// Get all subscriptions for a specific tenant (or all if scopeTenantId is null).
    /// Used for bulk toggle operations.
    /// </summary>
    Task<List<WebhookSubscription>> GetAllByTenantAsync(
        Guid? scopeTenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically increment subscription stats using SQL UPDATE.
    /// Avoids read-modify-write race conditions.
    /// </summary>
    Task IncrementStatsAtomicAsync(
        Guid subscriptionId,
        bool incrementTotal,
        bool incrementSuccess,
        bool incrementFailed,
        CancellationToken ct = default
    );

    // ─── Delivery Logs ────────────────────────────────────────────────

    /// <summary>
    /// Add a new delivery log entry.
    /// </summary>
    Task AddDeliveryLogAsync(WebhookDeliveryLog log, CancellationToken ct = default);

    /// <summary>
    /// Update an existing delivery log entry (status, NextRetryAt, etc.).
    /// </summary>
    Task UpdateDeliveryLogAsync(WebhookDeliveryLog log, CancellationToken ct = default);

    /// <summary>
    /// Get a delivery log by ID.
    /// </summary>
    Task<WebhookDeliveryLog?> GetDeliveryLogByIdAsync(Guid logId, CancellationToken ct = default);

    /// <summary>
    /// Get paginated delivery logs for a subscription, most recent first.
    /// Optionally filter by success status or delivery status.
    /// </summary>
    Task<(IReadOnlyList<WebhookDeliveryLog> Items, int Total)> GetDeliveryLogsAsync(
        Guid subscriptionId,
        int page,
        int pageSize,
        bool? isSuccess = null,
        DeliveryStatus? status = null,
        CancellationToken ct = default
    );

    // ─── Retry Queue ─────────────────────────────────────────────────

    /// <summary>
    /// Get delivery logs that are due for retry (Status = Retrying, NextRetryAt &lt;= now).
    /// Returns a capped batch to prevent memory pressure.
    /// </summary>
    Task<List<WebhookDeliveryLog>> GetDueRetriesAsync(
        int batchSize = 50,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically claims a due retry row by advancing <c>NextRetryAt</c> to
    /// <paramref name="leaseUntilUtc"/> only when it is still <see cref="DeliveryStatus.Retrying"/>
    /// and due as of <paramref name="utcNow"/>. Returns <see langword="false"/> if another worker
    /// already claimed or completed the delivery.
    /// </summary>
    Task<bool> TryClaimRetryAsync(
        Guid logId,
        DateTime utcNow,
        DateTime leaseUntilUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically persists the outcome of a claimed retry attempt under background-job RLS
    /// elevation only when the row is still <see cref="DeliveryStatus.Retrying"/> and fenced to
    /// <paramref name="expectedLeaseUntilUtc"/>. Returns <see langword="false"/> if the lease was
    /// reclaimed or finalized by another worker.
    /// </summary>
    Task<bool> TryCompleteRetryAsync(
        WebhookDeliveryLog log,
        DateTime expectedLeaseUntilUtc,
        CancellationToken ct = default
    );

    // ─── Dead Letter Queue ───────────────────────────────────────────

    /// <summary>
    /// Get paginated dead-lettered delivery logs for a subscription.
    /// </summary>
    Task<(IReadOnlyList<WebhookDeliveryLog> Items, int Total)> GetDeadLettersAsync(
        Guid subscriptionId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get up to the oldest 100 dead-lettered delivery logs for a subscription (for bounded replay-all).
    /// </summary>
    Task<List<WebhookDeliveryLog>> GetAllDeadLettersAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    );

    // ─── Analytics ───────────────────────────────────────────────────

    /// <summary>
    /// Get daily delivery stats for a subscription over a date range.
    /// Groups by date and returns totals for delivered, failed, and average latency.
    /// </summary>
    Task<List<DailyDeliveryStatsRow>> GetDailyStatsAsync(
        Guid subscriptionId,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get aggregate summary counts for a subscription.
    /// </summary>
    Task<WebhookAnalyticsSummary> GetAnalyticsSummaryAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get system-wide health summary across all subscriptions.
    /// Optionally scoped to a tenant.
    /// </summary>
    Task<WebhookHealthSummary> GetHealthSummaryAsync(
        Guid? scopeTenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Projects lightweight delivery telemetry rows strictly excluding payload, headers,
    /// response body, and request URL for dashboard aggregation.
    /// </summary>
    Task<IReadOnlyList<WebhookDashboardLogRow>> GetDashboardLogMetricsAsync(
        Guid? scopeTenantId,
        DateTime fromUtc,
        DateTime toUtc,
        IReadOnlyCollection<Guid> subscriptionIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns cross-endpoint recent delivery rows scoped to the caller's tenant boundary,
    /// strictly excluding payloads, headers, and response bodies.
    /// </summary>
    Task<(IReadOnlyList<WebhookRecentDeliveryRow> Items, int TotalCount)> GetRecentDeliveriesAsync(
        Guid? scopeTenantId,
        string statusFilter,
        int limit,
        WebhookEnvironment? environment = null,
        CancellationToken ct = default
    );

    // ─── Cleanup ─────────────────────────────────────────────────────

    /// <summary>
    /// Delete delivery logs older than the cutoff date.
    /// NEVER deletes logs with Status = Retrying or DeadLettered.
    /// Returns the number of rows deleted.
    /// </summary>
    Task<int> CleanupOldLogsAsync(
        DateTime cutoffDate,
        int batchSize = 1000,
        CancellationToken ct = default
    );

    // ─── Statistics ───────────────────────────────────────────────────

    /// <summary>
    /// Get aggregate delivery statistics for a subscription.
    /// Returns: TotalDeliveries, Successful, Failed, SuccessRate, AvgLatencyMs.
    /// </summary>
    Task<Dictionary<string, object>> GetDeliveryStatsAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    );

    // ─── Hierarchy ────────────────────────────────────────────────────

    /// <summary>
    /// Check if eventTenantId is a descendant of parentTenantId in the tenant hierarchy.
    /// Used by the webhook dispatch service for hierarchy-scoped subscriptions.
    /// </summary>
    Task<bool> IsDescendantTenantAsync(
        Guid parentTenantId,
        Guid eventTenantId,
        CancellationToken ct = default
    );
}

// ─── Analytics DTOs (repository layer) ────────────────────────────────

/// <summary>
/// Single day's delivery statistics row from the database.
/// </summary>
public record DailyDeliveryStatsRow(
    DateOnly Date,
    int Total,
    int Delivered,
    int Failed,
    double AvgLatencyMs
);

/// <summary>
/// Aggregate analytics summary for a single subscription.
/// <paramref name="FailedEvents"/> counts all unsuccessful attempted deliveries
/// (<c>Retrying + DeadLettered</c>); <paramref name="DeadLetteredCount"/> and
/// <paramref name="RetryingCount"/> provide its status breakdown.
/// </summary>
public record WebhookAnalyticsSummary(
    int TotalEvents,
    int DeliveredEvents,
    int FailedEvents,
    int DeadLetteredCount,
    int RetryingCount,
    double AvgLatencyMs,
    double P95LatencyMs
);

/// <summary>
/// Lightweight non-sensitive delivery metric projection for dashboard summaries.
/// Excludes payload JSON, request headers, response body, and URL query data.
/// </summary>
public record WebhookDashboardLogRow(
    Guid SubscriptionId,
    DateTime CreatedAt,
    bool IsSuccess,
    DeliveryStatus Status,
    double LatencyMs
);

/// <summary>
/// System-wide webhook health summary.
/// </summary>
public record WebhookHealthSummary(
    int ActiveEndpoints,
    int DisabledEndpoints,
    int AutoDisabledEndpoints,
    double SystemSuccessRate,
    int Last24hTotal,
    int Last24hDelivered,
    int Last24hFailed,
    int TotalDeadLettered,
    int TotalRetrying,
    double AvgLatencyMs
);
