using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Tenant Menu Override Repository component within the identity, billing, or system layers.
/// </summary>
public class TenantMenuOverrideRepository
    : Repository<TenantMenuOverride, Guid>,
        ITenantMenuOverrideRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="TenantMenuOverrideRepository"/>.
    /// </summary>
    public TenantMenuOverrideRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantMenuOverride>> GetByMenuItemIdAsync(
        Guid menuItemId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(o => o.MenuItemId == menuItemId && !o.IsDeleted)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantMenuOverride>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking().Where(new MenuOverrideByUserScopeSpec(adminId)).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantMenuOverride>> GetByAdminIdAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new MenuOverrideByUserScopeSpec(adminId, tenantId))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantMenuOverride>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(o =>
                o.TenantId == tenantId
                && o.Scope == MenuOverrideScope.Tenant
                && o.AdminId == null
                && !o.IsDeleted
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IAsyncDisposable?> AcquireHierarchyLockAsync(
        Guid? tenantId,
        Guid? adminId,
        CancellationToken ct = default
    )
    {
        var lockKey = TransactionLockHelper.BuildMenuHierarchyLockKey(tenantId, adminId);
        var localLease = await TransactionLockHelper.AcquireLocalGateAsync(lockKey, ct);
        try
        {
            await TenantRepository.AcquireHierarchyTransactionLockAsync(
                Context,
                lockKey,
                tenantId,
                ct
            );
            return localLease;
        }
        catch
        {
            await localLease.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Find an override by its composite key (MenuItemId + TenantId + AdminId).
    /// Includes soft-deleted records so the upsert logic can resurrect them
    /// instead of hitting a unique constraint violation.
    /// </summary>
    public async Task<TenantMenuOverride?> FindByKeyAsync(
        Guid menuItemId,
        Guid? tenantId,
        Guid? adminId,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .Where(o =>
                o.MenuItemId == menuItemId
                // Null-safe comparison: Oracle treats NULL = NULL as false
                && ((!o.TenantId.HasValue && !tenantId.HasValue) || o.TenantId == tenantId)
                && ((!o.AdminId.HasValue && !adminId.HasValue) || o.AdminId == adminId)
            )
            .OrderBy(o => o.IsDeleted ? 1 : 0)
            .ThenByDescending(o => o.ModifiedAt ?? o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantMenuOverride>> FindAllByKeyAsync(
        Guid menuItemId,
        Guid? tenantId,
        Guid? adminId,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .Where(o =>
                o.MenuItemId == menuItemId
                && ((!o.TenantId.HasValue && !tenantId.HasValue) || o.TenantId == tenantId)
                && ((!o.AdminId.HasValue && !adminId.HasValue) || o.AdminId == adminId)
            )
            .OrderBy(o => o.IsDeleted ? 1 : 0)
            .ThenByDescending(o => o.ModifiedAt ?? o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Get all overrides relevant for a specific admin's menu.
    /// Simple 2-clause query: personal (User) + organization (Tenant).
    /// </summary>
    public async Task<IReadOnlyList<TenantMenuOverride>> GetResolvedOverridesAsync(
        Guid? adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(o =>
                !o.IsDeleted
                && (
                    // Personal: exact admin + tenant context match
                    (
                        adminId.HasValue
                        && o.AdminId == adminId
                        && o.Scope == MenuOverrideScope.User
                        && (tenantId.HasValue ? o.TenantId == tenantId : !o.TenantId.HasValue)
                    )
                    // Organization: exact tenant match (adminId is null for tenant-scope)
                    || (
                        tenantId.HasValue
                        && o.TenantId == tenantId
                        && o.Scope == MenuOverrideScope.Tenant
                        && !o.AdminId.HasValue
                    )
                )
            )
            .OrderBy(o => o.ModifiedAt ?? o.CreatedAt)
            .ThenBy(o => o.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public Task<TenantMenuOverride?> FindLegacyUnscopedUserOverrideByIdAsync(
        Guid id,
        Guid adminId,
        CancellationToken ct = default
    ) =>
        DbSet
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                o =>
                    o.Id == id
                    && !o.IsDeleted
                    && o.Scope == MenuOverrideScope.User
                    && !o.TenantId.HasValue
                    && o.AdminId == adminId,
                ct
            );

    /// <inheritdoc />
    public Task<TenantMenuOverride?> FindLegacyUnscopedUserOverrideByKeyAsync(
        Guid menuItemId,
        Guid adminId,
        CancellationToken ct = default
    ) =>
        DbSet
            .IgnoreQueryFilters()
            .Where(o =>
                o.MenuItemId == menuItemId
                && !o.IsDeleted
                && o.Scope == MenuOverrideScope.User
                && !o.TenantId.HasValue
                && o.AdminId == adminId
            )
            .OrderByDescending(o => o.ModifiedAt ?? o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<
        IReadOnlyList<TenantMenuOverride>
    > GetActiveLegacyUnscopedUserOverridesByKeyAsync(
        Guid menuItemId,
        Guid adminId,
        CancellationToken ct = default
    ) =>
        await DbSet
            .IgnoreQueryFilters()
            .Where(o =>
                o.MenuItemId == menuItemId
                && !o.IsDeleted
                && o.Scope == MenuOverrideScope.User
                && !o.TenantId.HasValue
                && o.AdminId == adminId
            )
            .OrderByDescending(o => o.ModifiedAt ?? o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantMenuOverride>> GetActiveUserOverridesForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(o =>
                o.Scope == MenuOverrideScope.User
                && o.TenantId == tenantId
                && o.AdminId != null
                && !o.IsDeleted
            )
            .ToListAsync(ct);
    }
}
