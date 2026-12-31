namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Input parameters for deterministic multi-account connection resolution.
/// </summary>
public sealed record ConnectionResolutionRequest(
    Guid TenantId,
    string ProviderKey,
    string Purpose,
    Guid ActorPrincipalId,
    ConnectionResolutionMode Mode = ConnectionResolutionMode.NewOperation,
    Guid? ExplicitConnectionId = null,
    string? ExplicitExternalAccountId = null,
    string? OperationPinKey = null,
    bool AllowTenantDefaultFallback = true,
    bool AllowPlatformManagedFallback = false
)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"ConnectionResolutionRequest(TenantId={TenantId}, Provider={ProviderKey}, Purpose={Purpose}, Mode={Mode}, ExplicitConnectionId={ExplicitConnectionId})";
}
