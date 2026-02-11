using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class TenantMenuOverrideRepository
    : Repository<TenantMenuOverride, Guid>,
        ITenantMenuOverrideRepository
{
    public TenantMenuOverrideRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<TenantMenuOverride>> GetByMenuItemIdAsync(
        Guid menuItemId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(o => o.MenuItemId == menuItemId && !o.IsDeleted)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantMenuOverride>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(o => o.AdminId == adminId && o.Scope == MenuOverrideScope.User && !o.IsDeleted)
            .ToListAsync(ct);
    }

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

    public async Task<IReadOnlyList<TenantMenuOverride>> GetAncestorOverridesAsync(
        IEnumerable<Guid> ancestorTenantIds,
        CancellationToken ct = default
    )
    {
        var ids = ancestorTenantIds.ToList();
        return await AsNoTracking()
            .Where(o =>
                o.TenantId.HasValue
                && ids.Contains(o.TenantId.Value)
                && o.Scope == MenuOverrideScope.TenantAndChildren
                && o.AdminId == null
                && !o.IsDeleted
            )
            .ToListAsync(ct);
    }

    public async Task<TenantMenuOverride?> FindByKeyAsync(
        Guid menuItemId,
        Guid? tenantId,
        Guid? adminId,
        CancellationToken ct = default
    )
    {
        return await DbSet.FirstOrDefaultAsync(
            o =>
                o.MenuItemId == menuItemId
                // Null-safe comparison: Oracle treats NULL = NULL as false
                && ((!o.TenantId.HasValue && !tenantId.HasValue) || o.TenantId == tenantId)
                && ((!o.AdminId.HasValue && !adminId.HasValue) || o.AdminId == adminId)
                && !o.IsDeleted,
            ct
        );
    }

    public async Task<IReadOnlyList<TenantMenuOverride>> GetResolvedOverridesAsync(
        Guid? adminId,
        Guid? tenantId,
        IEnumerable<Guid> ancestorTenantIds,
        CancellationToken ct = default
    )
    {
        var ancestorIds = ancestorTenantIds.ToList();

        return await AsNoTracking()
            .Where(o =>
                !o.IsDeleted
                && (
                    // User scope: exact admin match
                    (o.AdminId == adminId && o.Scope == MenuOverrideScope.User)
                    // Tenant scope: exact tenant match
                    || (
                        o.TenantId == tenantId
                        && o.Scope == MenuOverrideScope.Tenant
                        && o.AdminId == null
                    )
                    // TenantAndChildren scope: own tenant OR ancestor match
                    || (
                        o.TenantId.HasValue
                        && (o.TenantId == tenantId || ancestorIds.Contains(o.TenantId.Value))
                        && o.Scope == MenuOverrideScope.TenantAndChildren
                        && o.AdminId == null
                    )
                    // Global overrides: both IDs null, TenantAndChildren scope
                    // (created by super admins — applies to everyone)
                    || (
                        !o.TenantId.HasValue
                        && !o.AdminId.HasValue
                        && o.Scope == MenuOverrideScope.TenantAndChildren
                    )
                )
            )
            .ToListAsync(ct);
    }
}
