using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for managing <see cref="Role"/> aggregates and tenant-scoped role queries.
/// </summary>
public partial class RoleRepository : Repository<Role, Guid>, IRoleRepository
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RoleRepository"/> class.
    /// </summary>
    public RoleRepository(IdentityDbContext context)
        : base(context) { }

    /// <summary>
    /// Retrieves a role by its unique code without change tracking.
    /// </summary>
    public async Task<Role?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(r => r.Code == code, ct);
    }

    /// <summary>
    /// Retrieves a tracked role with its active permissions and user group associations.
    /// </summary>
    public async Task<Role?> GetWithPermissionsAsync(Guid id, CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsSplitQuery() // Prevent Cartesian explosion with multiple collection includes
            .Include(r => r.RolePermissions.Where(rp => !rp.IsDeleted))
                .ThenInclude(rp => rp.Permission)
            .Include(r => r.UserGroupRoles.Where(ugr => !ugr.IsDeleted))
                .ThenInclude(ugr => ugr.UserGroup)
            .FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted, ct);
    }

    /// <summary>
    /// Retrieves all active roles belonging to a specific tenant without tracking.
    /// </summary>
    public async Task<IReadOnlyList<Role>> GetByTenantAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking().Where(r => r.TenantId == tenantId).ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves the super-administrator role for a tenant bypassing ambient tenant query filters.
    /// </summary>
    public async Task<Role?> GetTenantSuperAdminRoleAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        // Must bypass tenant isolation filter when called by a system admin creating a new tenant.
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.TenantId == tenantId && r.IsTenantSuperAdmin && !r.IsDeleted,
                ct
            );
    }

    /// <summary>
    /// Retrieves a tracked role by ID bypassing tenant isolation filters for system event handlers.
    /// </summary>
    public async Task<Role?> GetByIdIgnoringFiltersAsync(Guid id, CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted, ct);
    }

    /// <summary>
    /// Checks whether a role code is already in use, optionally excluding a specific role ID.
    /// </summary>
    public async Task<bool> CodeExistsAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(r => r.Code == code && (!excludeId.HasValue || r.Id != excludeId.Value), ct);
    }

    /// <summary>
    /// Checks whether a role code is already in use within an explicit tenant scope (or platform scope
    /// when <paramref name="tenantId"/> is null), bypassing ambient tenant query filters.
    /// </summary>
    public async Task<bool> CodeExistsAsync(
        string code,
        Guid? tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                r =>
                    !r.IsDeleted
                    && r.Code == code
                    && r.TenantId == tenantId
                    && (!excludeId.HasValue || r.Id != excludeId.Value),
                ct
            );
    }

    /// <summary>
    /// Filters the supplied role IDs down to those that currently exist.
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
            .Where(r => distinctIds.Contains(r.Id))
            .Select(r => r.Id)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves roles matching any of the supplied identifiers without tracking.
    /// </summary>
    public async Task<IReadOnlyList<Role>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    )
    {
        var distinctIds = ids.Distinct().ToArray();
        if (distinctIds.Length == 0)
            return Array.Empty<Role>();

        return await AsNoTracking().Where(r => distinctIds.Contains(r.Id)).ToListAsync(ct);
    }

    /// <summary>
    /// Searches roles by display name or code up to a maximum result limit.
    /// </summary>
    public async Task<IReadOnlyList<Role>> SearchByNameAsync(
        string query,
        int maxResults = 10,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new RoleSearchSpec(query))
            .OrderBy(r => r.NameEn)
            .Take(maxResults)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Counts roles within the accessible tenant scope without loading related entities.
    /// </summary>
    public async Task<int> CountAsync(
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters().Where(r => !r.IsDeleted);

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return 0;
            query = query.Where(r =>
                r.TenantId.HasValue && accessibleTenantIds.Contains(r.TenantId.Value)
            );
        }
        else
        {
            query = query.Where(r => r.TenantId == null);
        }

        return await query.CountAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetIdsByTenantIgnoringFiltersAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.TenantId == tenantId && !r.IsDeleted)
            .Select(r => r.Id)
            .ToListAsync(ct);
    }
}
