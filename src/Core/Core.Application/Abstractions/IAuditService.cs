using Core.Domain.Entities;

namespace Core.Application.Abstractions;

/// <summary>
/// Audit service for logging all system activity.
/// Implementations should be non-blocking for performance.
/// </summary>
public interface IAuditService
{
    /// <summary>
    /// Log an API request
    /// </summary>
    Task LogRequestAsync(
        string httpMethod,
        string endpoint,
        int statusCode,
        long durationMs,
        string? correlationId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Log a login attempt (success or failure)
    /// </summary>
    Task LogLoginAttemptAsync(
        string username,
        bool isSuccess,
        bool isOperationalUser,
        string? errorMessage = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Log an entity change (create, update, delete)
    /// </summary>
    Task LogEntityChangeAsync(
        string eventType,
        string entityType,
        string? entityId,
        string? oldValues,
        string? newValues,
        string? changedProperties = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Persists a committed entity-change audit event from a module outbox. Implementations must
    /// treat a repeated audit ID as successful delivery and propagate failures so the outbox retries.
    /// The default fails closed to preserve source compatibility without silently using a
    /// non-idempotent legacy write path.
    /// </summary>
    /// <param name="auditLog">The committed and redacted entity-change snapshot.</param>
    /// <param name="ct">Cancellation token for persistence.</param>
    /// <returns>A task that completes after the central audit write is durable.</returns>
    Task WriteCommittedEntityChangeAsync(AuditLog auditLog, CancellationToken ct = default) =>
        Task.FromException(
            new NotSupportedException(
                "This audit service does not support committed entity audit delivery."
            )
        );

    /// <summary>
    /// Log a security event (access denied, account locked, etc.)
    /// </summary>
    Task LogSecurityEventAsync(
        string eventType,
        string? details = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Log an error
    /// </summary>
    Task LogErrorAsync(
        string endpoint,
        string errorMessage,
        string? correlationId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Write a raw audit log entry
    /// </summary>
    Task WriteLogAsync(AuditLog log, CancellationToken ct = default);

    /// <summary>
    /// Write a batch of raw audit log entries sequentially in bounded database saves.
    /// </summary>
    Task WriteLogsAsync(IEnumerable<AuditLog> logs, CancellationToken ct = default);
}
