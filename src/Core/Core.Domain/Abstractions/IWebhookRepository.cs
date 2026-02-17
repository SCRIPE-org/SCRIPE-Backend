using Core.Domain.Entities;

namespace Core.Domain.Abstractions;

/// <summary>
/// Repository interface for webhook subscriptions and delivery logs.
/// </summary>
public interface IWebhookRepository
{
    // ─── Subscriptions ────────────────────────────────────────────────

    /// <summary>
    /// Get a single subscription by ID.
    /// </summary>
    Task<WebhookSubscription?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get all active subscriptions that listen for a specific event type.
    /// Used by the delivery service to fan-out events.
    /// </summary>
    Task<List<WebhookSubscription>> GetActiveByEventAsync(
        string eventType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a paginated list of subscriptions with optional search and status filter.
    /// </summary>
    Task<(IReadOnlyList<WebhookSubscription> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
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
    /// Hard-delete a subscription (cascades to delivery logs).
    /// </summary>
    Task DeleteAsync(WebhookSubscription subscription, CancellationToken ct = default);

    // ─── Delivery Logs ────────────────────────────────────────────────

    /// <summary>
    /// Add a new delivery log entry.
    /// </summary>
    Task AddDeliveryLogAsync(WebhookDeliveryLog log, CancellationToken ct = default);

    /// <summary>
    /// Get paginated delivery logs for a subscription, most recent first.
    /// </summary>
    Task<(IReadOnlyList<WebhookDeliveryLog> Items, int Total)> GetDeliveryLogsAsync(
        Guid subscriptionId,
        int page,
        int pageSize,
        bool? isSuccess = null,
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
}
