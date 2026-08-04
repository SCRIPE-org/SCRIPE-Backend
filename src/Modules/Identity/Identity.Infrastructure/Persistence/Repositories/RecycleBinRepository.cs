using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for recycle bin operations.
/// Uses IgnoreQueryFilters() to bypass the global soft-delete filter.
/// </summary>
public class RecycleBinRepository : IRecycleBinRepository
{
    private readonly IdentityDbContext _context;

    public RecycleBinRepository(IdentityDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Tenant>> GetDeletedTenantsAsync(CancellationToken ct = default)
    {
        return await _context
            .Tenants.IgnoreQueryFilters()
            .Where(new IsDeletedSpec<Tenant>())
            .Include(t => t.ParentTenant)
            .OrderByDescending(t => t.DeletedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Admin>> GetDeletedAdminsAsync(Guid? tenantId = null, CancellationToken ct = default)
    {
        var query = _context
            .Admins.IgnoreQueryFilters()
            .Where(new IsDeletedSpec<Admin>());
        if (tenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == tenantId.Value);
        }
        return await query
            .Include(a => a.Tenant)
            .OrderByDescending(a => a.DeletedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<User>> GetDeletedUsersAsync(Guid? tenantId = null, CancellationToken ct = default)
    {
        var query = _context
            .Users.IgnoreQueryFilters()
            .Where(new IsDeletedSpec<User>());
        if (tenantId.HasValue)
        {
            query = query.Where(u => u.TenantId == tenantId.Value);
        }
        return await query
            .Include(u => u.Tenant)
            .OrderByDescending(u => u.DeletedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Role>> GetDeletedRolesAsync(Guid? tenantId = null, CancellationToken ct = default)
    {
        var query = _context
            .Roles.IgnoreQueryFilters()
            .Where(new IsDeletedSpec<Role>());
        if (tenantId.HasValue)
        {
            query = query.Where(r => r.TenantId == tenantId.Value);
        }
        return await query
            .Include(r => r.Tenant)
            .OrderByDescending(r => r.DeletedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<UserGroup>> GetDeletedUserGroupsAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = _context
            .UserGroups.IgnoreQueryFilters()
            .Where(new IsDeletedSpec<UserGroup>());
        if (tenantId.HasValue)
        {
            query = query.Where(g => g.TenantId == tenantId.Value);
        }
        return await query
            .Include(g => g.Tenant)
            .OrderByDescending(g => g.DeletedAt)
            .ToListAsync(ct);
    }

    public async Task<Tenant?> RestoreTenantAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _context
            .Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == id && t.IsDeleted, ct);

        if (entity != null)
        {
            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;
            await _context.SaveChangesAsync(ct);
        }

        return entity;
    }

    public async Task<Admin?> RestoreAdminAsync(Guid id, Guid? tenantId = null, CancellationToken ct = default)
    {
        var entity = await _context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a => a.Id == id && a.IsDeleted && (!tenantId.HasValue || a.TenantId == tenantId.Value),
                ct
            );

        if (entity != null)
        {
            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;
            await _context.SaveChangesAsync(ct);
        }

        return entity;
    }

    public async Task<User?> RestoreUserAsync(Guid id, Guid? tenantId = null, CancellationToken ct = default)
    {
        var entity = await _context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                u => u.Id == id && u.IsDeleted && (!tenantId.HasValue || u.TenantId == tenantId.Value),
                ct
            );

        if (entity != null)
        {
            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;
            await _context.SaveChangesAsync(ct);
        }

        return entity;
    }

    public async Task<Role?> RestoreRoleAsync(Guid id, Guid? tenantId = null, CancellationToken ct = default)
    {
        var entity = await _context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r => r.Id == id && r.IsDeleted && (!tenantId.HasValue || r.TenantId == tenantId.Value),
                ct
            );

        if (entity != null)
        {
            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;
            await _context.SaveChangesAsync(ct);
        }

        return entity;
    }

    public async Task<UserGroup?> RestoreUserGroupAsync(
        Guid id,
        bool restoreAdmins = false,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var entity = await _context
            .UserGroups.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                g => g.Id == id && g.IsDeleted && (!tenantId.HasValue || g.TenantId == tenantId.Value),
                ct
            );

        if (entity != null)
        {
            // Cache the deletion timestamp before resetting it, to synchronize Admin restoring
            var previousDeletedAt = entity.DeletedAt;

            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;

            // Restore relationships to this group (Admins)
            // ONLY restore AdminUserGroups that were soft-deleted EXACTLY when the UserGroup was deleted.
            if (previousDeletedAt.HasValue)
            {
                var groupDeletedAt = previousDeletedAt.Value;
                var minTime = groupDeletedAt.AddSeconds(-5);
                var maxTime = groupDeletedAt.AddSeconds(5);

                await _context
                    .AdminUserGroups.IgnoreQueryFilters()
                    .Where(aug =>
                        aug.UserGroupId == id
                        && aug.IsDeleted
                        && aug.DeletedAt >= minTime
                        && aug.DeletedAt <= maxTime
                    )
                    .ExecuteUpdateAsync(
                        setters =>
                            setters
                                .SetProperty(x => x.IsDeleted, false)
                                .SetProperty(x => x.DeletedAt, (DateTime?)null)
                                .SetProperty(x => x.DeletedBy, (Guid?)null),
                        ct
                    );
            }

            if (restoreAdmins)
            {
                // Find admins who were in this group and soft-deleted. Restore them.
                var adminIdsInGroup = await _context
                    .AdminUserGroups.Where(aug => aug.UserGroupId == id)
                    .Select(aug => aug.AdminId)
                    .ToListAsync(ct);

                if (adminIdsInGroup.Count > 0)
                {
                    await _context
                        .Admins.IgnoreQueryFilters()
                        .Where(a => a.IsDeleted && adminIdsInGroup.Contains(a.Id))
                        .ExecuteUpdateAsync(
                            setters =>
                                setters
                                    .SetProperty(a => a.IsDeleted, false)
                                    .SetProperty(a => a.DeletedAt, (DateTime?)null)
                                    .SetProperty(a => a.DeletedBy, (Guid?)null),
                            ct
                        );
                }
            }

            await _context.SaveChangesAsync(ct);
        }

        return entity;
    }

    /// <inheritdoc />
    public async Task<int> CascadeRestoreTenantChildrenAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var totalRestored = 0;

        // 1. Restore all soft-deleted admins belonging to this tenant
        // Guardian flags (IsProtected, IsLastSuperAdminInTenant) are preserved from before deletion
        var adminsRestored = await _context
            .Admins.IgnoreQueryFilters()
            .Where(a => a.IsDeleted && a.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.IsDeleted, false)
                        .SetProperty(a => a.DeletedAt, (DateTime?)null)
                        .SetProperty(a => a.DeletedBy, (Guid?)null),
                ct
            );
        totalRestored += adminsRestored;

        // 2. Restore all soft-deleted roles belonging to this tenant
        // Guardian flags (IsPermissionLocked, IsTenantSuperAdmin, etc.) are preserved from before deletion
        var rolesRestored = await _context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.IsDeleted && r.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(r => r.IsDeleted, false)
                        .SetProperty(r => r.DeletedAt, (DateTime?)null)
                        .SetProperty(r => r.DeletedBy, (Guid?)null),
                ct
            );
        totalRestored += rolesRestored;

        // 3. Restore all soft-deleted users belonging to this tenant
        var usersRestored = await _context
            .Users.IgnoreQueryFilters()
            .Where(u => u.IsDeleted && u.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.IsDeleted, false)
                        .SetProperty(u => u.DeletedAt, (DateTime?)null)
                        .SetProperty(u => u.DeletedBy, (Guid?)null),
                ct
            );
        totalRestored += usersRestored;

        // 4. Restore all soft-deleted user groups belonging to this tenant
        var userGroupsRestored = await _context
            .UserGroups.IgnoreQueryFilters()
            .Where(g => g.IsDeleted && g.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(g => g.IsDeleted, false)
                        .SetProperty(g => g.DeletedAt, (DateTime?)null)
                        .SetProperty(g => g.DeletedBy, (Guid?)null),
                ct
            );
        totalRestored += userGroupsRestored;

        return totalRestored;
    }
}
