using Plugins.Domain.Entities;
using Plugins.Domain.Enums;

namespace Plugins.Domain.Interfaces;

public interface IPluginDefinitionRepository : IRepository<PluginDefinition, Guid>
{
    Task<PluginDefinition?> GetByKeyAsync(string key, CancellationToken ct = default);
    Task<List<PluginDefinition>> GetPublishedAsync(CancellationToken ct = default);
    Task<bool> KeyExistsAsync(string key, Guid? excludeId = null, CancellationToken ct = default);
}

public interface IPluginVersionRepository : IRepository<PluginVersion, Guid>
{
    Task<PluginVersion?> GetLatestAsync(Guid pluginDefinitionId, CancellationToken ct = default);
    Task<List<PluginVersion>> GetByPluginAsync(Guid pluginDefinitionId, CancellationToken ct = default);
}

public interface IPluginInstallationRepository : IRepository<PluginInstallation, Guid>
{
    Task<List<PluginInstallation>> GetByTenantAsync(Guid tenantId, CancellationToken ct = default);
    Task<PluginInstallation?> GetByTenantAndPluginAsync(Guid tenantId, Guid pluginDefinitionId, CancellationToken ct = default);
    Task<int> CountActiveByTenantAsync(Guid tenantId, CancellationToken ct = default);
    Task<List<PluginInstallation>> GetActiveByStatusAsync(InstallationStatus status, CancellationToken ct = default);
}

public interface IPluginDataStoreRepository : IRepository<PluginDataStore, Guid>
{
    Task<PluginDataStore?> GetAsync(Guid installationId, string ns, string key, CancellationToken ct = default);
    Task<List<PluginDataStore>> GetByNamespaceAsync(Guid installationId, string ns, CancellationToken ct = default);
    Task UpsertAsync(PluginDataStore entry, CancellationToken ct = default);
    Task DeleteAsync(Guid installationId, string ns, string key, CancellationToken ct = default);
    Task DeleteByInstallationAsync(Guid installationId, CancellationToken ct = default);
    Task<long> GetTotalSizeByTenantAsync(Guid tenantId, CancellationToken ct = default);
}

public interface IPluginExecutionLogRepository : IRepository<PluginExecutionLog, Guid>
{
    Task<List<PluginExecutionLog>> GetByInstallationAsync(Guid installationId, int page, int pageSize, CancellationToken ct = default);
    Task<int> CountTotalAsync(Guid installationId, CancellationToken ct = default);
}

public interface IPluginWebhookSubscriptionRepository : IRepository<PluginWebhookSubscription, Guid>
{
    Task<List<PluginWebhookSubscription>> GetByInstallationAsync(Guid installationId, CancellationToken ct = default);
    Task<List<PluginWebhookSubscription>> GetActiveByEventTypeAsync(string eventType, CancellationToken ct = default);
}

public interface IPluginApiKeyRepository : IRepository<PluginApiKey, Guid>
{
    Task<PluginApiKey?> GetActiveByHashAsync(string keyHash, Guid installationId, CancellationToken ct = default);
    Task<List<PluginApiKey>> GetByInstallationAsync(Guid installationId, CancellationToken ct = default);
}
