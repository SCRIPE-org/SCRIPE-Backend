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
        bool isAdmin,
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
}
