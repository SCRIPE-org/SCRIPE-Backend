namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Read-only source catalog supplying candidate connection bindings from existing owning modules.
/// </summary>
public interface IConnectionBindingCatalog
{
    /// <summary>Returns tenant-owned connection candidates for <paramref name="tenantId"/> and <paramref name="providerKey"/>.</summary>
    Task<IReadOnlyList<ConnectionBindingCandidate>> GetTenantBindingsAsync(
        Guid tenantId,
        string providerKey,
        CancellationToken ct = default
    );

    /// <summary>Returns platform-managed connection candidates for <paramref name="providerKey"/>.</summary>
    Task<IReadOnlyList<ConnectionBindingCandidate>> GetPlatformManagedBindingsAsync(
        string providerKey,
        CancellationToken ct = default
    );
}
