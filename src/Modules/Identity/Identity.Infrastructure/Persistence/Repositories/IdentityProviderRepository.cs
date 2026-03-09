using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class IdentityProviderRepository
    : Repository<IdentityProvider, Guid>,
        IIdentityProviderRepository
{
    private readonly IdentityDbContext _context;

    public IdentityProviderRepository(IdentityDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<IdentityProvider?> GetBySlugAsync(
        string slug,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(ip => ip.Slug == slug && ip.TenantId == tenantId, ct);
    }

    public async Task<bool> SlugExistsAsync(
        string slug,
        Guid? tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(ip => ip.Slug == slug && ip.TenantId == tenantId);

        if (excludeId.HasValue)
        {
            query = query.Where(ip => ip.Id != excludeId.Value);
        }

        return await query.AnyAsync(ct);
    }

    public async Task<IReadOnlyList<IdentityProvider>> GetEnabledForAdminsAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(ip =>
                ip.EnabledForAdmins
                && ip.IsActive
                && (ip.TenantId == null || ip.TenantId == tenantId)
            )
            .OrderBy(ip => ip.DisplayOrder)
            .ThenBy(ip => ip.Name)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<IdentityProvider>> GetEnabledForUsersAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(ip =>
                ip.EnabledForUsers
                && ip.IsActive
                && (ip.TenantId == null || ip.TenantId == tenantId)
            )
            .OrderBy(ip => ip.DisplayOrder)
            .ThenBy(ip => ip.Name)
            .ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<IdentityProvider> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().AsQueryable();

        // Filter by tenant scope: show system-wide (null) + tenant-specific
        if (tenantId.HasValue)
        {
            query = query.Where(ip => ip.TenantId == null || ip.TenantId == tenantId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(ip =>
                ip.Name.ToLower().Contains(term)
                || ip.Slug.ToLower().Contains(term)
                || (ip.Authority != null && ip.Authority.ToLower().Contains(term))
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(ip => ip.DisplayOrder)
            .ThenBy(ip => ip.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTracking().CountAsync(ip => ip.TenantId == tenantId, ct);
    }
}
