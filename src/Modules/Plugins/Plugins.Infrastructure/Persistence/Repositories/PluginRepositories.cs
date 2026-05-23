using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="PluginDefinition"/> entities.
/// Provides lookups by unique key, published status filtering, and key uniqueness checks.
/// </summary>
public class PluginDefinitionRepository(PluginsDbContext context)
    : Repository<PluginDefinition, Guid>(context), IPluginDefinitionRepository
{
    /// <inheritdoc/>
    public async Task<PluginDefinition?> GetByKeyAsync(string key, CancellationToken ct = default)
        => await AsNoTracking().FirstOrDefaultAsync(x => x.Key == key, ct);

    /// <inheritdoc/>
    public async Task<List<PluginDefinition>> GetPublishedAsync(CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.Status == PluginStatus.Published)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);

    /// <inheritdoc/>
    public async Task<bool> KeyExistsAsync(string key, Guid? excludeId = null, CancellationToken ct = default)
    {
        var query = AsNoTracking().Where(x => x.Key == key);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(ct);
    }
}

/// <summary>
/// EF Core repository for <see cref="PluginVersion"/> entities.
/// Supports retrieval of the latest version and version history for a plugin definition.
/// </summary>
public class PluginVersionRepository(PluginsDbContext context)
    : Repository<PluginVersion, Guid>(context), IPluginVersionRepository
{
    /// <inheritdoc/>
    public async Task<PluginVersion?> GetLatestAsync(Guid pluginDefinitionId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginDefinitionId == pluginDefinitionId && x.IsLatest)
            .FirstOrDefaultAsync(ct);

    /// <inheritdoc/>
    public async Task<List<PluginVersion>> GetByPluginAsync(Guid pluginDefinitionId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginDefinitionId == pluginDefinitionId)
            .OrderByDescending(x => x.ReleasedAt)
            .ToListAsync(ct);
}

/// <summary>
/// EF Core repository for <see cref="PluginInstallation"/> entities.
/// Handles tenant-scoped queries, active installation counts, and status-based filtering.
/// </summary>
public class PluginInstallationRepository(PluginsDbContext context)
    : Repository<PluginInstallation, Guid>(context), IPluginInstallationRepository
{
    /// <inheritdoc/>
    public async Task<List<PluginInstallation>> GetByTenantAsync(Guid tenantId, CancellationToken ct = default)
        => await AsNoTracking()
            .Include(x => x.PluginDefinition)
            .Include(x => x.PluginVersion)
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.InstalledAt)
            .ToListAsync(ct);

    /// <inheritdoc/>
    public async Task<PluginInstallation?> GetByTenantAndPluginAsync(Guid tenantId, Guid pluginDefinitionId, CancellationToken ct = default)
        => await AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.PluginDefinitionId == pluginDefinitionId, ct);

    /// <inheritdoc/>
    public async Task<int> CountActiveByTenantAsync(Guid tenantId, CancellationToken ct = default)
        => await AsNoTracking()
            .CountAsync(x => x.TenantId == tenantId && x.Status == InstallationStatus.Active, ct);

    /// <inheritdoc/>
    public async Task<List<PluginInstallation>> GetActiveByStatusAsync(InstallationStatus status, CancellationToken ct = default)
        => await AsNoTracking()
            .Include(x => x.PluginDefinition)
            .Where(x => x.Status == status)
            .ToListAsync(ct);

    /// <inheritdoc/>
    /// <remarks>
    /// G19: DB-level filter for health check job — returns ONLY Tier 2 Active installations
    /// that have a non-null BaseUrl. This avoids loading Tier 1, Disabled, or unconfigured
    /// installations into memory during the health check background job.
    /// </remarks>
    public async Task<List<PluginInstallation>> GetActiveTier2ForHealthCheckAsync(CancellationToken ct = default)
        => await AsNoTracking()
            .Include(x => x.PluginDefinition)
            .Where(x => x.Status == InstallationStatus.Active
                     && x.PluginDefinition != null
                     && x.PluginDefinition.Tier == PluginTier.Tier2
                     && x.PluginDefinition.BaseUrl != null
                     && x.PluginDefinition.BaseUrl != string.Empty)
            .ToListAsync(ct);
}

/// <summary>
/// EF Core repository for <see cref="PluginDataStore"/> entities.
/// Supports namespaced key-value CRUD, upsert semantics, bulk deletion,
/// and tenant-level storage size aggregation.
/// </summary>
public class PluginDataStoreRepository(PluginsDbContext context)
    : Repository<PluginDataStore, Guid>(context), IPluginDataStoreRepository
{
    /// <inheritdoc/>
    public async Task<PluginDataStore?> GetAsync(Guid installationId, string ns, string key, CancellationToken ct = default)
        => await AsNoTracking()
            .FirstOrDefaultAsync(x => x.PluginInstallationId == installationId && x.Namespace == ns && x.Key == key, ct);

    /// <inheritdoc/>
    public async Task<List<PluginDataStore>> GetByNamespaceAsync(Guid installationId, string ns, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId && x.Namespace == ns)
            .OrderBy(x => x.Key)
            .ToListAsync(ct);

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    public async Task DeleteAsync(Guid installationId, string ns, string key, CancellationToken ct = default)
    {
        var entry = await context.Set<PluginDataStore>()
            .FirstOrDefaultAsync(x => x.PluginInstallationId == installationId && x.Namespace == ns && x.Key == key, ct);
        if (entry is not null)
            context.Set<PluginDataStore>().Remove(entry);
    }

    /// <inheritdoc/>
    public async Task DeleteByInstallationAsync(Guid installationId, CancellationToken ct = default)
    {
        var entries = await context.Set<PluginDataStore>()
            .Where(x => x.PluginInstallationId == installationId)
            .ToListAsync(ct);
        context.Set<PluginDataStore>().RemoveRange(entries);
    }

    /// <inheritdoc/>
    public async Task<long> GetTotalSizeByTenantAsync(Guid tenantId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .SumAsync(x => x.ValueSizeBytes, ct);
}

/// <summary>
/// EF Core repository for <see cref="PluginExecutionLog"/> entities.
/// Provides paginated log retrieval and total count for a specific installation.
/// </summary>
public class PluginExecutionLogRepository(PluginsDbContext context)
    : Repository<PluginExecutionLog, Guid>(context), IPluginExecutionLogRepository
{
    /// <inheritdoc/>
    public async Task<List<PluginExecutionLog>> GetByInstallationAsync(Guid installationId, int page, int pageSize, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId)
            .OrderByDescending(x => x.ExecutedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

    /// <inheritdoc/>
    public async Task<int> CountTotalAsync(Guid installationId, CancellationToken ct = default)
        => await AsNoTracking()
            .CountAsync(x => x.PluginInstallationId == installationId, ct);
}

/// <summary>
/// EF Core repository for <see cref="PluginWebhookSubscription"/> entities.
/// Supports installation-scoped listing and event-type based active subscription filtering.
/// </summary>
public class PluginWebhookSubscriptionRepository(PluginsDbContext context)
    : Repository<PluginWebhookSubscription, Guid>(context), IPluginWebhookSubscriptionRepository
{
    /// <inheritdoc/>
    public async Task<List<PluginWebhookSubscription>> GetByInstallationAsync(Guid installationId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId)
            .ToListAsync(ct);

    /// <inheritdoc/>
    public async Task<List<PluginWebhookSubscription>> GetActiveByEventTypeAsync(string eventType, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.EventType == eventType && x.IsActive)
            .ToListAsync(ct);
}

/// <summary>
/// EF Core repository for <see cref="PluginApiKey"/> entities.
/// Provides hash-based key validation and installation-scoped key listing.
/// </summary>
public class PluginApiKeyRepository(PluginsDbContext context)
    : Repository<PluginApiKey, Guid>(context), IPluginApiKeyRepository
{
    /// <inheritdoc/>
    public async Task<PluginApiKey?> GetActiveByHashAsync(string keyHash, Guid installationId, CancellationToken ct = default)
        => await AsNoTracking()
            .FirstOrDefaultAsync(x => x.KeyHash == keyHash && x.PluginInstallationId == installationId && x.IsActive, ct);

    /// <inheritdoc/>
    public async Task<List<PluginApiKey>> GetByInstallationAsync(Guid installationId, CancellationToken ct = default)
        => await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId)
            .ToListAsync(ct);
}
