using Core.Application.Common;

namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Journal persisting connector operation intent BEFORE remote calls and enforcing
/// immutable pinned connection/account/idempotency identity per CON-DEC-08.
/// </summary>
public interface IConnectorOperationJournal
{
    /// <summary>
    /// Grants exclusive execution or reconciliation for the tenant's operation until disposal.
    /// Returns null when another caller holds the operation. Implementations must coordinate
    /// across all executors sharing the journal.
    /// </summary>
    IDisposable? TryAcquireOperation(Guid tenantId, string operationKey);

    /// <summary>Gets an existing operation record by <paramref name="tenantId"/> and <paramref name="operationKey"/>.</summary>
    Task<ConnectorOperationRecord?> GetAsync(
        Guid tenantId,
        string operationKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Persists initial operation intent before dispatch, or returns the existing record when
    /// pinned identity matches; fails closed on connection/account/idempotency conflict.
    /// </summary>
    Task<Result<ConnectorOperationRecord>> RecordIntentBeforeCallAsync(
        ConnectorOperationRecord intent,
        CancellationToken ct = default
    );

    /// <summary>Updates attempt count, status, and sanitized diagnostics for an existing intent.</summary>
    Task<ConnectorOperationRecord> UpdateStateAsync(
        Guid tenantId,
        string operationKey,
        ConnectorOperationExecutionStatus status,
        int attemptCount,
        ConnectionHealthFailureCategory failureCategory = ConnectionHealthFailureCategory.None,
        string? diagnosticCode = null,
        CancellationToken ct = default
    );
}
