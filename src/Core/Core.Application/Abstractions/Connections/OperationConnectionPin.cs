namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Immutable pin associating an executed or in-flight operation with its exact original
/// provider, connection instance, external account, and idempotency key.
/// </summary>
public sealed record OperationConnectionPin(
    string OperationPinKey,
    Guid TenantId,
    string ProviderKey,
    Guid ConnectionId,
    string ExternalAccountId,
    string? IdempotencyKey,
    DateTimeOffset PinnedAtUtc
)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"OperationConnectionPin(Key={OperationPinKey}, TenantId={TenantId}, Provider={ProviderKey}, ConnectionId={ConnectionId})";
}
