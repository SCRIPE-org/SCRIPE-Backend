using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for managing <see cref="UserGroup"/> aggregates, memberships, and role mappings.
/// </summary>
public partial class UserGroupRepository : Repository<UserGroup, Guid>, IUserGroupRepository
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UserGroupRepository"/> class.
    /// </summary>
    public UserGroupRepository(IdentityDbContext context)
        : base(context) { }

    /// <summary>
    /// Retrieves a paginated list of user groups filtered by tenant scope, active status, and search query.
    /// </summary>
    public async Task<(IReadOnlyList<UserGroup> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool strictTenantFilter = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters()
            .Where(g => !g.IsDeleted)
            .AsSplitQuery()
            .Include(g => g.UserGroupMemberships)
            .Include(g => g.UserGroupRoles)
            .AsQueryable();

        if (strictTenantFilter)
        {
            query = query.Where(g => g.TenantId == tenantId);
        }
        else if (tenantId.HasValue)
        {
            query = query.Where(g => g.TenantId == tenantId.Value);
        }
        else if (accessibleTenantIds != null)
        {
            var idList = accessibleTenantIds.ToList();
            query = query.Where(g => g.TenantId.HasValue && idList.Contains(g.TenantId.Value));
        }
        else
        {
            query = query.Where(g => g.TenantId == null);
        }

        if (isActive.HasValue)
            query = query.Where(g => g.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLowerInvariant();
            query = query.Where(g =>
                g.NameEn.ToLower().Contains(s)
                || g.NameAr.ToLower().Contains(s)
                || g.Code.ToLower().Contains(s)
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(g => g.NameEn)
            .ThenBy(g => g.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <summary>
    /// Retrieves a tracked user group with its tenant, members, roles, permissions, and restrictions.
    /// </summary>
    public async Task<UserGroup?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryable()
            .AsSplitQuery()
            .Include(g => g.Tenant)
            .Include(g => g.UserGroupMemberships)
                .ThenInclude(aug => aug.User)
            .Include(g => g.UserGroupRoles)
                .ThenInclude(ugr => ugr.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .Include(g => g.UserGroupRestrictions)
            .FirstOrDefaultAsync(g => g.Id == id, ct);
    }

    /// <summary>
    /// Filters the supplied group IDs down to those that currently exist.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetExistingIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    )
    {
        var distinctIds = ids.Distinct().ToArray();
        if (distinctIds.Length == 0)
            return Array.Empty<Guid>();

        return await AsNoTracking()
            .Where(g => distinctIds.Contains(g.Id))
            .Select(g => g.Id)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves all user groups belonging to a specific tenant with memberships and roles loaded.
    /// </summary>
    public async Task<IReadOnlyList<UserGroup>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .AsSplitQuery()
            .Include(g => g.UserGroupMemberships)
            .Include(g => g.UserGroupRoles)
            .Where(g => g.TenantId == tenantId)
            .OrderBy(g => g.NameEn)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves all active user groups that contain the specified administrator, including group
    /// field-level restrictions for bulk self-evasion enforcement.
    /// </summary>
    public async Task<IReadOnlyList<UserGroup>> GetGroupsForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .AsSplitQuery()
            .Include(g => g.UserGroupRestrictions)
            .Where(g =>
                !g.IsDeleted
                && g.UserGroupMemberships.Any(aug => !aug.IsDeleted && aug.UserId == adminId)
            )
            .OrderBy(g => g.NameEn)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Checks whether a user group code already exists within a tenant, optionally excluding an ID.
    /// </summary>
    public async Task<bool> CodeExistsInTenantAsync(
        string code,
        Guid? tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(
                g =>
                    g.TenantId == tenantId
                    && g.Code == code
                    && (!excludeId.HasValue || g.Id != excludeId.Value),
                ct
            );
    }

    /// <summary>
    /// Counts user groups owned by a tenant bypassing ambient tenant query filters.
    /// </summary>
    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters().CountAsync(g => g.TenantId == tenantId, ct);
    }

    /// <summary>
    /// Retrieves the distinct administrator IDs assigned to a user group.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetMemberAdminIdsAsync(
        Guid groupId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        return await context
            .UserGroupMemberships.Where(aug => aug.UserGroupId == groupId)
            .Select(aug => aug.UserId)
            .Distinct()
            .ToListAsync(ct);
    }
}
