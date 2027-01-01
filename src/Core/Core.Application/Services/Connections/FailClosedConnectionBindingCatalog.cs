using Core.Application.Abstractions.Connections;

namespace Core.Application.Services.Connections;

/// <summary>
/// Default fail-closed catalog returning zero candidate bindings until an owning module
/// supplies tenant/platform connection records.
/// </summary>
public sealed class FailClosedConnectionBindingCatalog : IConnectionBindingCatalog
{
    /// <inheritdoc />
    public Task<IReadOnlyList<ConnectionBindingCandidate>> GetTenantBindingsAsync(
        Guid tenantId,
        string providerKey,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<ConnectionBindingCandidate>>([]);

    /// <inheritdoc />
    public Task<IReadOnlyList<ConnectionBindingCandidate>> GetPlatformManagedBindingsAsync(
        string providerKey,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<ConnectionBindingCandidate>>([]);
}
