namespace Core.Application.Events;

/// <summary>
/// Result of executing an outbox/event handler through <see cref="IInboxIdempotencyGuard"/>.
/// </summary>
public enum InboxExecutionOutcome
{
    /// <summary>
    /// Handler executed and an <c>(EventId, HandlerName)</c> receipt was persisted.
    /// </summary>
    Processed = 0,

    /// <summary>
    /// Event was already processed for the specified subscriber <c>HandlerName</c>; execution skipped cleanly.
    /// </summary>
    SkippedDuplicate = 1,
}

/// <summary>
/// Module-scoped persistence store backing <see cref="IInboxIdempotencyGuard"/> keyed by
/// <c>(EventId, HandlerName)</c> so distinct subscribers preserve fan-out while per-handler duplicates
/// deduplicate cleanly.
/// </summary>
public interface IInboxReceiptStore
{
    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="eventId"/> has already been recorded for
    /// <paramref name="handlerName"/>.
    /// </summary>
    Task<bool> HasProcessedAsync(
        Guid eventId,
        string handlerName,
        CancellationToken ct = default
    );

    /// <summary>
    /// Records the <c>(EventId, HandlerName)</c> receipt atomically. Returns <see langword="false"/>
    /// when another concurrent delivery already committed the same composite key.
    /// </summary>
    Task<bool> TryRecordProcessedAsync(
        Guid eventId,
        string handlerName,
        DateTime processedOnUtc,
        CancellationToken ct = default
    );
}

/// <summary>
/// Ensures at-most-once execution per <c>(EventId, HandlerName)</c> consumer pair without collapsing
/// independent subscribers consuming the same event.
/// </summary>
public interface IInboxIdempotencyGuard
{
    /// <summary>
    /// Executes <paramref name="handler"/> if <c>(eventId, handlerName)</c> has not yet been processed,
    /// persisting the receipt on completion.
    /// </summary>
    Task<InboxExecutionOutcome> TryExecuteAsync(
        Guid eventId,
        string handlerName,
        IInboxReceiptStore store,
        Func<CancellationToken, Task> handler,
        CancellationToken ct = default
    );
}
