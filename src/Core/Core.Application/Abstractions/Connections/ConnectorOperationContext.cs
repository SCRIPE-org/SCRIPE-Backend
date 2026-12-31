namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Immutable execution context for a connector adapter call.
/// Carries identity, binding, capability, purpose, and continuity references without raw secrets.
/// </summary>
public sealed record ConnectorOperationContext(
    Guid TenantId,
    Guid ConnectionId,
    string ProviderKey,
    string ExternalAccountId,
    string ContractVersion,
    string RequiredCapability,
    string Purpose,
    Guid ActorPrincipalId,
    string CorrelationId,
    string? ExpectedPriorExternalAccountId = null
)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"ConnectorOperationContext(TenantId={TenantId}, ConnectionId={ConnectionId}, "
        + $"Provider={ProviderKey}, Capability={RequiredCapability}, Version={ContractVersion}, "
        + $"Purpose={Purpose}, CorrelationId={CorrelationId})";
}
