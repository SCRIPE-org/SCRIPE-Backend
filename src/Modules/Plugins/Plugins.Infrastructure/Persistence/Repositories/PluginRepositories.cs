using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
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
    : Repository<PluginDefinition, Guid>(context),
        IPluginDefinitionRepository
{
    /// <inheritdoc/>
    public async Task<PluginDefinition?> GetByKeyAsync(
        string key,
        CancellationToken cancellationToken = default
    ) => await AsNoTracking().FirstOrDefaultAsync(x => x.Key == key, cancellationToken);

    /// <inheritdoc/>
    public async Task<PluginDefinition?> GetByIdReadOnlyAsync(
        Guid id,
        CancellationToken cancellationToken = default
    ) => await AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    /// <inheritdoc/>
    public async Task<List<PluginDefinition>> GetAllReadOnlyAsync(
        CancellationToken cancellationToken = default
    ) => await AsNoTracking().OrderBy(x => x.Name).ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<List<PluginDefinition>> GetPublishedAsync(
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Where(x => x.Status == PluginStatus.Published)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<bool> KeyExistsAsync(
        string key,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default
    )
    {
        var query = AsNoTracking().Where(x => x.Key == key);
        if (excludeId.HasValue)
            query = query.Where(x => x.Id != excludeId.Value);
        return await query.AnyAsync(cancellationToken);
    }
}

/// <summary>
/// EF Core repository for <see cref="PluginVersion"/> entities.
/// Supports retrieval of the latest version and version history for a plugin definition.
/// </summary>
public class PluginVersionRepository(PluginsDbContext context)
    : Repository<PluginVersion, Guid>(context),
        IPluginVersionRepository
{
    /// <inheritdoc/>
    public async Task<PluginVersion?> GetLatestAsync(
        Guid pluginDefinitionId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Where(x => x.PluginDefinitionId == pluginDefinitionId && x.IsLatest)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<List<PluginVersion>> GetByPluginAsync(
        Guid pluginDefinitionId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Where(x => x.PluginDefinitionId == pluginDefinitionId)
            .OrderByDescending(x => x.ReleasedAt)
            .ToListAsync(cancellationToken);
}

/// <summary>
/// EF Core repository for <see cref="PluginInstallation"/> entities.
/// Handles tenant-scoped queries, active installation counts, and status-based filtering.
/// </summary>
public class PluginInstallationRepository(PluginsDbContext context)
    : Repository<PluginInstallation, Guid>(context),
        IPluginInstallationRepository
{
    /// <inheritdoc/>
    public override async Task<PluginInstallation?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        await context
            .PluginInstallations.Include(x => x.PluginDefinition)
            .Include(x => x.PermissionGrants)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

    /// <inheritdoc/>
    public async Task<List<PluginInstallation>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Include(x => x.PluginDefinition)
            .Include(x => x.PluginVersion)
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.InstalledAt)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<PluginInstallation?> GetByTenantAndPluginAsync(
        Guid tenantId,
        Guid pluginDefinitionId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.TenantId == tenantId && x.PluginDefinitionId == pluginDefinitionId,
                cancellationToken
            );

    /// <inheritdoc/>
    public async Task<bool> ExistsForTenantAsync(
        Guid installationId,
        Guid tenantId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .AnyAsync(x => x.Id == installationId && x.TenantId == tenantId, cancellationToken);

    /// <inheritdoc/>
    public async Task<int> CountActiveByTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .CountAsync(
                x => x.TenantId == tenantId && x.Status == InstallationStatus.Active,
                cancellationToken
            );

    /// <inheritdoc/>
    public async Task<List<PluginInstallation>> GetActiveByStatusAsync(
        InstallationStatus status,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Include(x => x.PluginDefinition)
            .Where(x => x.Status == status)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    /// <remarks>
    /// G19: DB-level filter for health check job — returns ONLY Tier 2 Active installations
    /// that have a non-null BaseUrl. This avoids loading Tier 1, Disabled, or unconfigured
    /// installations into memory during the health check background job.
    /// IgnoreQueryFilters: PluginHealthCheckJob runs with no HttpContext, so the tenant global
    /// filter would otherwise only match TenantId == null installations, silently skipping
    /// health checks for every real tenant's Tier 2 plugin installations.
    /// </remarks>
    public async Task<List<PluginInstallation>> GetActiveTier2ForHealthCheckAsync(
        CancellationToken cancellationToken = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "PluginInstallationRepository.GetActiveTier2ForHealthCheck"
        );
        return await AsNoTrackingIgnoreFilters()
            .Include(x => x.PluginDefinition)
            .Where(x =>
                !x.IsDeleted
                && x.Status == InstallationStatus.Active
                && x.PluginDefinition != null
                && !x.PluginDefinition.IsDeleted
                && x.PluginDefinition.Tier == PluginTier.Tier2
                && x.PluginDefinition.BaseUrl != null
                && x.PluginDefinition.BaseUrl != string.Empty
            )
            .ToListAsync(cancellationToken);
    }
}

/// <summary>
/// EF Core repository for <see cref="PluginDataStore"/> entities.
/// Supports namespaced key-value CRUD, upsert semantics, bulk deletion,
/// and tenant-level storage size aggregation.
/// </summary>
public class PluginDataStoreRepository(PluginsDbContext context)
    : Repository<PluginDataStore, Guid>(context),
        IPluginDataStoreRepository
{
    /// <inheritdoc/>
    public async Task<PluginDataStore?> GetAsync(
        Guid installationId,
        string ns,
        string key,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.PluginInstallationId == installationId && x.Namespace == ns && x.Key == key,
                cancellationToken
            );

    /// <inheritdoc/>
    public async Task<List<PluginDataStore>> GetByNamespaceAsync(
        Guid installationId,
        string ns,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId && x.Namespace == ns)
            .OrderBy(x => x.Key)
            .Skip((Math.Max(1, page) - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task UpsertAsync(
        PluginDataStore entry,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await context
            .Set<PluginDataStore>()
            .FirstOrDefaultAsync(
                x =>
                    x.PluginInstallationId == entry.PluginInstallationId
                    && x.Namespace == entry.Namespace
                    && x.Key == entry.Key,
                cancellationToken
            );

        if (existing is null)
            await context.Set<PluginDataStore>().AddAsync(entry, cancellationToken);
        else
        {
            existing.ValueJson = entry.ValueJson;
            existing.ValueSizeBytes = entry.ValueSizeBytes;
        }
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(
        Guid installationId,
        string ns,
        string key,
        CancellationToken cancellationToken = default
    )
    {
        var entry = await context
            .Set<PluginDataStore>()
            .FirstOrDefaultAsync(
                x => x.PluginInstallationId == installationId && x.Namespace == ns && x.Key == key,
                cancellationToken
            );
        if (entry is not null)
            context.Set<PluginDataStore>().Remove(entry);
    }

    /// <inheritdoc/>
    public async Task DeleteByInstallationAsync(
        Guid installationId,
        CancellationToken cancellationToken = default
    )
    {
        var entries = await context
            .Set<PluginDataStore>()
            .Where(x => x.PluginInstallationId == installationId)
            .ToListAsync(cancellationToken);
        context.Set<PluginDataStore>().RemoveRange(entries);
    }

    /// <inheritdoc/>
    public async Task<long> GetTotalSizeByTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .SumAsync(x => x.ValueSizeBytes, cancellationToken);
}

/// <summary>
/// EF Core repository for <see cref="PluginExecutionLog"/> entities.
/// Provides paginated log retrieval and total count for a specific installation.
/// </summary>
public class PluginExecutionLogRepository(PluginsDbContext context)
    : Repository<PluginExecutionLog, Guid>(context),
        IPluginExecutionLogRepository
{
    /// <inheritdoc/>
    public async Task<List<PluginExecutionLog>> GetByInstallationAsync(
        Guid installationId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId)
            .OrderByDescending(x => x.ExecutedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<int> CountTotalAsync(
        Guid installationId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .CountAsync(x => x.PluginInstallationId == installationId, cancellationToken);
}

/// <summary>
/// EF Core repository for <see cref="PluginWebhookSubscription"/> entities.
/// Supports installation-scoped listing and event-type based active subscription filtering.
/// </summary>
public class PluginWebhookSubscriptionRepository(PluginsDbContext context)
    : Repository<PluginWebhookSubscription, Guid>(context),
        IPluginWebhookSubscriptionRepository
{
    /// <inheritdoc/>
    public async Task<List<PluginWebhookSubscription>> GetByInstallationAsync(
        Guid installationId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<List<PluginWebhookSubscription>> GetActiveByEventTypeAsync(
        string eventType,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Where(x => x.EventType == eventType && x.IsActive)
            .ToListAsync(cancellationToken);
}

/// <summary>
/// EF Core repository for <see cref="PluginApiKey"/> entities.
/// Provides hash-based key validation and installation-scoped key listing.
/// </summary>
public class PluginApiKeyRepository(PluginsDbContext context)
    : Repository<PluginApiKey, Guid>(context),
        IPluginApiKeyRepository
{
    /// <inheritdoc/>
    public async Task<PluginApiKey?> GetActiveByHashAsync(
        string keyHash,
        Guid installationId,
        CancellationToken cancellationToken = default
    ) =>
        await context
            .PluginApiKeys.Include(x => x.PluginInstallation)
                .ThenInclude(x => x!.PermissionGrants)
            .FirstOrDefaultAsync(
                x =>
                    x.KeyHash == keyHash
                    && x.PluginInstallationId == installationId
                    && x.IsActive
                    && !x.IsDeleted,
                cancellationToken
            );

    /// <inheritdoc/>
    public async Task<List<PluginApiKey>> GetByInstallationAsync(
        Guid installationId,
        CancellationToken cancellationToken = default
    ) =>
        await AsNoTracking()
            .Where(x => x.PluginInstallationId == installationId)
            .ToListAsync(cancellationToken);
}
