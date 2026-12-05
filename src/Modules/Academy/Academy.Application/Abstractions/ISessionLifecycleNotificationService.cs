namespace Academy.Application.Abstractions;

/// <summary>
/// Service managing session lifecycle notification events, reminders, and durable idempotency.
/// </summary>
public interface ISessionLifecycleNotificationService
{
    /// <summary>
    /// Sweeps sessions scheduled within the reminder window (15 minutes before scheduled start UTC)
    /// and dispatches durable in-app and SignalR notifications to assigned coaches and authorized operations users.
    /// Idempotent across retries, restarts, and multiple nodes.
    /// </summary>
    Task<int> ProcessDueRemindersAsync(
        DateTime? referenceTimeUtc = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Dispatches in-app and SignalR notifications to assigned coaches and authorized operations users
    /// when a session actually transitions to Completed status.
    /// Checks actual session state at delivery time and guarantees durable idempotency.
    /// </summary>
    Task<bool> NotifySessionCompletedAsync(
        Guid tenantId,
        Guid sessionId,
        CancellationToken ct = default
    );
}
