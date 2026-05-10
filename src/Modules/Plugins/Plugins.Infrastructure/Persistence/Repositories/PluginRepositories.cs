using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.Persistence.Repositories;

public class PluginDefinitionRepository(PluginsDbContext context)
    : Repository<PluginDefinition, Guid>(context), IPluginDefinitionRepository
{
    public async Task<PluginDefinition?> GetByKeyAsync(string key, CancellationToken ct = default)
        => await AsNoTracking().FirstOrDefaultAsync(x => x.Key == key, ct);

    public async Task<List<PluginDefinition>> GetPublishedAsync(CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.Status == PluginStatus.Published)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);

    public async Task<bool> KeyExistsAsync(string key, Guid? excludeId = null, CancellationToken ct = default)
    {
        var query = AsNoTracking().Where(x => x.Key == key);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }
}

public class PluginVersionRepository(PluginsDbContext context)
    : Repository<PluginVersion, Guid>(context), IPluginVersionRepository
{
    public async Task<PluginVersion?> GetLatestAsync(Guid pluginDefinitionId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginDefinitionId == pluginDefinitionId && x.IsLatest)
            .FirstOrDefaultAsync(ct);

    public async Task<List<PluginVersion>> GetByPluginAsync(Guid pluginDefinitionId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginDefinitionId == pluginDefinitionId)
            .OrderByDescending(x => x.ReleasedAt)
            .ToListAsync(ct);
}

public class PluginInstallationRepository(PluginsDbContext context)
    : Repository<PluginInstallation, Guid>(context), IPluginInstallationRepository
{
    public async Task<List<PluginInstallation>> GetByTenantAsync(Guid tenantId, CancellationToken ct = default)
        => await AsNoTracking()
            .Include(x => x.PluginDefinition)
            .Include(x => x.PluginVersion)
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.InstalledAt)
            .ToListAsync(ct);

    public async Task<PluginInstallation?> GetByTenantAndPluginAsync(Guid tenantId, Guid pluginDefinitionId, CancellationToken ct = default)
        => await AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.PluginDefinitionId == pluginDefinitionId, ct);

    public async Task<int> CountActiveByTenantAsync(Guid tenantId, CancellationToken ct = default)
        => await AsNoTracking()
            .CountAsync(x => x.TenantId == tenantId && x.Status == InstallationStatus.Active, ct);

    public async Task<List<PluginInstallation>> GetActiveByStatusAsync(InstallationStatus status, CancellationToken ct = default)
        => await AsNoTracking()
            .Include(x => x.PluginDefinition)
            .Where(x => x.Status == status)
            .ToListAsync(ct);
}

public class PluginDataStoreRepository(PluginsDbContext context)
    : Repository<PluginDataStore, Guid>(context), IPluginDataStoreRepository
{
    public async Task<PluginDataStore?> GetAsync(Guid installationId, string ns, string key, CancellationToken ct = default)
        => await AsNoTracking()
            .FirstOrDefaultAsync(x => x.PluginInstallationId == installationId && x.Namespace == ns && x.Key == key, ct);

    public async Task<List<PluginDataStore>> GetByNamespaceAsync(Guid installationId, string ns, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId && x.Namespace == ns)
            .OrderBy(x => x.Key)
            .ToListAsync(ct);

    public async Task UpsertAsync(PluginDataStore entry, CancellationToken ct = default)
    {
        var existing = await context.Set<PluginDataStore>()
            .FirstOrDefaultAsync(x => x.PluginInstallationId == entry.PluginInstallationId && x.Namespace == entry.Namespace && x.Key == entry.Key, ct);

        if (existing is null)
            await context.Set<PluginDataStore>().AddAsync(entry, ct);
        else
        {
            existing.ValueJson = entry.ValueJson;
            existing.ValueSizeBytes = entry.ValueSizeBytes;
        }
    }

    public async Task DeleteAsync(Guid installationId, string ns, string key, CancellationToken ct = default)
    {
        var entry = await context.Set<PluginDataStore>()
            .FirstOrDefaultAsync(x => x.PluginInstallationId == installationId && x.Namespace == ns && x.Key == key, ct);
        if (entry is not null)
            context.Set<PluginDataStore>().Remove(entry);
    }

    public async Task DeleteByInstallationAsync(Guid installationId, CancellationToken ct = default)
    {
        var entries = await context.Set<PluginDataStore>()
            .Where(x => x.PluginInstallationId == installationId)
            .ToListAsync(ct);
        context.Set<PluginDataStore>().RemoveRange(entries);
    }

    public async Task<long> GetTotalSizeByTenantAsync(Guid tenantId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .SumAsync(x => x.ValueSizeBytes, ct);
}

public class PluginExecutionLogRepository(PluginsDbContext context)
    : Repository<PluginExecutionLog, Guid>(context), IPluginExecutionLogRepository
{
    public async Task<List<PluginExecutionLog>> GetByInstallationAsync(Guid installationId, int page, int pageSize, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId)
            .OrderByDescending(x => x.ExecutedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

    public async Task<int> CountTotalAsync(Guid installationId, CancellationToken ct = default)
        => await AsNoTracking()
            .CountAsync(x => x.PluginInstallationId == installationId, ct);
}

public class PluginWebhookSubscriptionRepository(PluginsDbContext context)
    : Repository<PluginWebhookSubscription, Guid>(context), IPluginWebhookSubscriptionRepository
{
    public async Task<List<PluginWebhookSubscription>> GetByInstallationAsync(Guid installationId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId)
            .ToListAsync(ct);

    public async Task<List<PluginWebhookSubscription>> GetActiveByEventTypeAsync(string eventType, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.EventType == eventType && x.IsActive)
            .ToListAsync(ct);
}

public class PluginApiKeyRepository(PluginsDbContext context)
    : Repository<PluginApiKey, Guid>(context), IPluginApiKeyRepository
{
    public async Task<PluginApiKey?> GetActiveByHashAsync(string keyHash, Guid installationId, CancellationToken ct = default)
        => await AsNoTracking()
            .FirstOrDefaultAsync(x => x.KeyHash == keyHash && x.PluginInstallationId == installationId && x.IsActive, ct);

    public async Task<List<PluginApiKey>> GetByInstallationAsync(Guid installationId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId)
            .ToListAsync(ct);
}
