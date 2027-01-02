namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Operation-aware resilient execution and pinned reconciliation engine built atop
/// <see cref="IConnectorPreCallGate"/> and <see cref="IConnectionLifecycleCoordinator"/>.
/// </summary>
public interface IConnectorResilientExecutor
{
    /// <summary>
    /// Authorizes connection lifecycle and W1 pre-call gates, persists intent prior to remote
    /// dispatch, and executes <paramref name="remoteCallAsync"/> with bounded operation-aware
    /// retry, Retry-After clamping, and per-connection circuit breaker governance.
    /// </summary>
    Task<ConnectorResilientExecutionResult> ExecuteAsync(
        IConnectorAdapter adapter,
        ConnectorOperationContext context,
        ConnectionStateSnapshot connectionSnapshot,
        string operationKey,
        string? idempotencyKey,
        ConnectorOperationSafety safety,
        Func<IConnectorCredentialVaultHandle, int, CancellationToken, Task<ConnectorRemoteCallResponse>> remoteCallAsync,
        ConnectorExecutionPolicyOptions? options = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reconciles a previously journaled uncertain operation strictly against its original pinned
    /// connection, external account, and idempotency key.
    /// </summary>
    Task<ConnectorReconciliationResult> ReconcileAsync(
        IConnectorAdapter adapter,
        Guid tenantId,
        Guid actorPrincipalId,
        string operationKey,
        string contractVersion,
        string requiredCapability,
        string reconciliationPurpose,
        string correlationId,
        ConnectionStateSnapshot pinnedConnectionSnapshot,
        Func<ConnectorOperationRecord, IConnectorCredentialVaultHandle, CancellationToken, Task<ConnectorReconciliationStatus>> reconcileCallAsync,
        CancellationToken ct = default
    );
}
