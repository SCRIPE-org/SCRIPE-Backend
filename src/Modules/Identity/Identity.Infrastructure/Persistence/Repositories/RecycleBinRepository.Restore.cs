using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Entity-specific soft-delete restoration operations for <see cref="RecycleBinRepository"/>.
/// </summary>
public partial class RecycleBinRepository
{
    /// <inheritdoc />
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

    /// <inheritdoc />
    public async Task<global::Identity.Domain.Entities.User?> RestoreAdminAsync(
        Guid id,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var entity = await _context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == id
                    && a.IsDeleted
                    && (!tenantId.HasValue || a.TenantId == tenantId.Value),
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

    /// <inheritdoc />
    public async Task<CustomerAccount?> RestoreCustomerAccountAsync(
        Guid id,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var entity = await _context
            .CustomerAccounts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                u =>
                    u.Id == id
                    && u.IsDeleted
                    && (!tenantId.HasValue || u.TenantId == tenantId.Value),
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

    /// <inheritdoc />
    public async Task<Role?> RestoreRoleAsync(
        Guid id,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var entity = await _context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r =>
                    r.Id == id
                    && r.IsDeleted
                    && (!tenantId.HasValue || r.TenantId == tenantId.Value),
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

    /// <inheritdoc />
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
                g =>
                    g.Id == id
                    && g.IsDeleted
                    && (!tenantId.HasValue || g.TenantId == tenantId.Value),
                ct
            );

        if (entity != null)
        {
            var previousDeletedAt = entity.DeletedAt;

            entity.IsDeleted = false;
            entity.DeletedAt = null;
            entity.DeletedBy = null;

            if (previousDeletedAt.HasValue)
            {
                var groupDeletedAt = previousDeletedAt.Value;
                var minTime = groupDeletedAt.AddSeconds(-5);
                var maxTime = groupDeletedAt.AddSeconds(5);

                await _context
                    .UserGroupMemberships.Where(aug =>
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
                var adminIdsInGroup = await _context
                    .UserGroupMemberships.Where(aug => aug.UserGroupId == id)
                    .Select(aug => aug.UserId)
                    .ToListAsync(ct);

                if (adminIdsInGroup.Count > 0)
                {
                    await _context
                        .Users.IgnoreQueryFilters()
                        .Where(a =>
                            a.IsDeleted
                            && adminIdsInGroup.Contains(a.Id)
                            && (!tenantId.HasValue || a.TenantId == tenantId.Value)
                        )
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
}
