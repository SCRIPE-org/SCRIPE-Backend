namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Result of reconciling an uncertain connector operation against its pinned account.
/// </summary>
public sealed record ConnectorReconciliationResult(
    ConnectorReconciliationStatus Status,
    ConnectorOperationRecord? OperationRecord,
    string? DiagnosticCode = null
);
