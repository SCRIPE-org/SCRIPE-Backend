namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Three-dimensional state snapshot of a bound external connection (Lifecycle + Auth + Health).
/// </summary>
public sealed record ConnectionStateSnapshot(
    Guid ConnectionId,
    Guid TenantId,
    string ProviderKey,
    string ExternalAccountId,
    ConnectionLifecycleState LifecycleState,
    ConnectionAuthState AuthState,
    ConnectionHealthObservation Health,
    DateTimeOffset UpdatedAtUtc,
    string? DiagnosticCode = null
)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"ConnectionStateSnapshot(ConnectionId={ConnectionId}, TenantId={TenantId}, Provider={ProviderKey}, Lifecycle={LifecycleState}, Auth={AuthState}, Health={Health.Status})";
}
