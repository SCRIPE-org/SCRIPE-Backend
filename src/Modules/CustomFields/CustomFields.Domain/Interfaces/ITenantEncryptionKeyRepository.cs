using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// Repository interface for managing tenant encryption key lifecycle.
/// </summary>
public interface ITenantEncryptionKeyRepository : IRepository<CustomFieldTenantEncryptionKey, Guid>
{
    /// <summary>
    /// Retrieves the active encryption key configuration for a specific tenant.
    /// </summary>
    Task<CustomFieldTenantEncryptionKey?> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves the active encryption key configuration by tenant code.
    /// </summary>
    Task<CustomFieldTenantEncryptionKey?> GetByTenantCodeAsync(
        string tenantCode,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves all tenant keys requiring background rewrap or monitoring.
    /// </summary>
    Task<IReadOnlyList<CustomFieldTenantEncryptionKey>> GetAllKeysAsync(
        CancellationToken ct = default
    );
}
