using Plugins.Domain.Entities;
using Plugins.Domain.Enums;

namespace Plugins.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="PluginDefinition"/> persistence.
/// Provides key-based lookup, published catalog retrieval, and uniqueness validation.
/// </summary>
public interface IPluginDefinitionRepository : IRepository<PluginDefinition, Guid>
{
    /// <summary>Retrieves a plugin definition by its unique string key.</summary>
    Task<PluginDefinition?> GetByKeyAsync(string key, CancellationToken ct = default);

    /// <summary>Retrieves a plugin definition for read-only detail views.</summary>
    Task<PluginDefinition?> GetByIdReadOnlyAsync(Guid id, CancellationToken ct = default);

    /// <summary>Returns all plugin definitions for read-only platform administration views.</summary>
    Task<List<PluginDefinition>> GetAllReadOnlyAsync(CancellationToken ct = default);

    /// <summary>Returns all plugins with Published status for the marketplace catalog.</summary>
    Task<List<PluginDefinition>> GetPublishedAsync(CancellationToken ct = default);

    /// <summary>Checks if a key already exists, optionally excluding a specific definition ID.</summary>
    Task<bool> KeyExistsAsync(string key, Guid? excludeId = null, CancellationToken ct = default);
}

/// <summary>
/// Repository contract for <see cref="PluginVersion"/> persistence.
/// Provides version retrieval by plugin definition.
/// </summary>
public interface IPluginVersionRepository : IRepository<PluginVersion, Guid>
{
    /// <summary>Gets the latest version (IsLatest == true) for a plugin definition.</summary>
    Task<PluginVersion?> GetLatestAsync(Guid pluginDefinitionId, CancellationToken ct = default);

    /// <summary>Gets all versions for a plugin definition ordered by release date.</summary>
    Task<List<PluginVersion>> GetByPluginAsync(
        Guid pluginDefinitionId,
        CancellationToken ct = default
    );
}

/// <summary>
/// Repository contract for <see cref="PluginInstallation"/> persistence.
/// Provides tenant-scoped lookup, active count aggregation, and status-based filtering.
/// </summary>
public interface IPluginInstallationRepository : IRepository<PluginInstallation, Guid>
{
    /// <summary>Gets all installations for a specific tenant.</summary>
    Task<List<PluginInstallation>> GetByTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Gets a tenant's installation of a specific plugin (unique combination).</summary>
    Task<PluginInstallation?> GetByTenantAndPluginAsync(
        Guid tenantId,
        Guid pluginDefinitionId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether an installation belongs to a tenant without loading the entity.</summary>
    Task<bool> ExistsForTenantAsync(
        Guid installationId,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Counts active installations for a tenant (for quota enforcement).</summary>
    Task<int> CountActiveByTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Gets all installations in a specific status across all tenants.</summary>
    Task<List<PluginInstallation>> GetActiveByStatusAsync(
        InstallationStatus status,
        CancellationToken ct = default
    );

    /// <summary>
    /// G19: Gets only Active Tier 2 installations that have a BaseUrl configured.
    /// Used by the health check job to avoid loading irrelevant records (Tier 1, disabled, unconfigured).
    /// </summary>
    Task<List<PluginInstallation>> GetActiveTier2ForHealthCheckAsync(
        CancellationToken ct = default
    );
}

/// <summary>
/// Repository contract for <see cref="PluginDataStore"/> persistence.
/// Provides namespace/key-based CRUD, upsert, bulk deletion, and storage size tracking.
/// </summary>
public interface IPluginDataStoreRepository : IRepository<PluginDataStore, Guid>
{
    /// <summary>Gets a single data entry by installation, namespace, and key.</summary>
    Task<PluginDataStore?> GetAsync(
        Guid installationId,
        string ns,
        string key,
        CancellationToken ct = default
    );

    /// <summary>Gets a page of entries (ordered by key) in a namespace for a specific installation.</summary>
    Task<List<PluginDataStore>> GetByNamespaceAsync(
        Guid installationId,
        string ns,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>Creates or updates a data entry (insert-or-update pattern).</summary>
    Task UpsertAsync(PluginDataStore entry, CancellationToken ct = default);

    /// <summary>Deletes a single data entry by installation, namespace, and key.</summary>
    Task DeleteAsync(Guid installationId, string ns, string key, CancellationToken ct = default);

    /// <summary>Deletes all data entries for an installation (used during uninstall).</summary>
    Task DeleteByInstallationAsync(Guid installationId, CancellationToken ct = default);

    /// <summary>Calculates total storage bytes consumed by a tenant across all plugins.</summary>
    Task<long> GetTotalSizeByTenantAsync(Guid tenantId, CancellationToken ct = default);
}

/// <summary>
/// Repository contract for <see cref="PluginExecutionLog"/> persistence.
/// Provides paginated retrieval and total count for monitoring dashboards.
/// </summary>
public interface IPluginExecutionLogRepository : IRepository<PluginExecutionLog, Guid>
{
    /// <summary>Gets paginated execution logs for a specific installation.</summary>
    Task<List<PluginExecutionLog>> GetByInstallationAsync(
        Guid installationId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>Counts total execution log entries for an installation.</summary>
    Task<int> CountTotalAsync(Guid installationId, CancellationToken ct = default);
}

/// <summary>
/// Repository contract for <see cref="PluginWebhookSubscription"/> persistence.
/// Provides installation-scoped and event-type-based subscription retrieval.
/// </summary>
public interface IPluginWebhookSubscriptionRepository : IRepository<PluginWebhookSubscription, Guid>
{
    /// <summary>Gets all webhook subscriptions for a specific installation.</summary>
    Task<List<PluginWebhookSubscription>> GetByInstallationAsync(
        Guid installationId,
        CancellationToken ct = default
    );

    /// <summary>Gets all active subscriptions listening for a specific event type.</summary>
    Task<List<PluginWebhookSubscription>> GetActiveByEventTypeAsync(
        string eventType,
        CancellationToken ct = default
    );
}

/// <summary>
/// Repository contract for <see cref="PluginApiKey"/> persistence.
/// Provides hash-based key validation and installation-scoped key listing.
/// </summary>
public interface IPluginApiKeyRepository : IRepository<PluginApiKey, Guid>
{
    /// <summary>Validates an API key by looking up its hash for a specific installation.</summary>
    Task<PluginApiKey?> GetActiveByHashAsync(
        string keyHash,
        Guid installationId,
        CancellationToken ct = default
    );

    /// <summary>Gets all API keys issued to a specific installation.</summary>
    Task<List<PluginApiKey>> GetByInstallationAsync(
        Guid installationId,
        CancellationToken ct = default
    );
}
