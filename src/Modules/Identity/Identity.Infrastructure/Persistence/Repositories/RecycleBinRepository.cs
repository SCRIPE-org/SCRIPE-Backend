using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for recycle bin queries and restorations.
/// Uses IgnoreQueryFilters() to access soft-deleted records across tenants.
/// </summary>
public partial class RecycleBinRepository : IRecycleBinRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecycleBinRepository"/> class.
    /// </summary>
    /// <param name="context">The identity database context.</param>
    public RecycleBinRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Tenant>> GetDeletedTenantsAsync(CancellationToken ct = default)
    {
        return await _context
            .Tenants.IgnoreQueryFilters()
            .Where(new IsDeletedSpec<Tenant>())
            .Include(t => t.ParentTenant)
            .OrderByDescending(t => t.DeletedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetDeletedAdminsAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = _context.Users.IgnoreQueryFilters().Where(new IsDeletedSpec<global::Identity.Domain.Entities.User>());
        if (tenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == tenantId.Value);
        }
        return await query
            .Include(a => a.Tenant)
            .OrderByDescending(a => a.DeletedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CustomerAccount>> GetDeletedCustomerAccountsAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = _context
            .CustomerAccounts.IgnoreQueryFilters()
            .Where(new IsDeletedSpec<CustomerAccount>());
        if (tenantId.HasValue)
        {
            query = query.Where(u => u.TenantId == tenantId.Value);
        }
        return await query
            .Include(u => u.Tenant)
            .OrderByDescending(u => u.DeletedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Role>> GetDeletedRolesAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = _context.Roles.IgnoreQueryFilters().Where(new IsDeletedSpec<Role>());
        if (tenantId.HasValue)
        {
            query = query.Where(r => r.TenantId == tenantId.Value);
        }
        return await query
            .Include(r => r.Tenant)
            .OrderByDescending(r => r.DeletedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserGroup>> GetDeletedUserGroupsAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = _context.UserGroups.IgnoreQueryFilters().Where(new IsDeletedSpec<UserGroup>());
        if (tenantId.HasValue)
        {
            query = query.Where(g => g.TenantId == tenantId.Value);
        }
        return await query
            .Include(g => g.Tenant)
            .OrderByDescending(g => g.DeletedAt)
            .ToListAsync(ct);
    }
}
