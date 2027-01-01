namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Secret-free diagnostic quarantine entry recorded when connection resolution fails closed
/// on ambiguity, default conflicts, or historical merchant drift.
/// </summary>
public sealed record ConnectionQuarantineEntry(
    Guid QuarantineId,
    Guid TenantId,
    string ProviderKey,
    Guid? ConnectionId,
    string? OperationPinKey,
    ConnectionQuarantineReason Reason,
    string DiagnosticCode,
    DateTimeOffset QuarantinedAtUtc
)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"ConnectionQuarantineEntry(Id={QuarantineId}, TenantId={TenantId}, Provider={ProviderKey}, ConnectionId={ConnectionId}, Reason={Reason}, Code={DiagnosticCode})";
}
