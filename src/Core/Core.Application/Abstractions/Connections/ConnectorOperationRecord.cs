namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Secret-free durable/journaled intent and execution record for a connector operation pinned
/// to an immutable connection and external account per CON-DEC-08.
/// </summary>
public sealed record ConnectorOperationRecord(
    Guid TenantId,
    string ProviderKey,
    Guid ConnectionId,
    string ExternalAccountId,
    string OperationKey,
    string? IdempotencyKey,
    ConnectorOperationSafety Safety,
    ConnectorOperationExecutionStatus Status,
    int AttemptCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    ConnectionHealthFailureCategory LastFailureCategory = ConnectionHealthFailureCategory.None,
    string? SanitizedDiagnosticCode = null
)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"ConnectorOperationRecord(TenantId={TenantId}, Provider={ProviderKey}, ConnectionId={ConnectionId}, OperationKey={OperationKey}, Status={Status}, Attempts={AttemptCount})";
}
