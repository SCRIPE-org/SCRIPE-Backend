namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Final result of executing an operation through <see cref="IConnectorResilientExecutor"/>.
/// </summary>
public sealed record ConnectorResilientExecutionResult(
    ConnectorOperationOutcome Outcome,
    ConnectorOperationRecord? OperationRecord,
    int AttemptsUsed,
    bool CircuitBreakerTripped = false,
    string? DiagnosticCode = null
)
{
    /// <summary>Returns <see langword="true"/> when execution succeeded.</summary>
    public bool IsSucceeded => Outcome == ConnectorOperationOutcome.Succeeded;
}
