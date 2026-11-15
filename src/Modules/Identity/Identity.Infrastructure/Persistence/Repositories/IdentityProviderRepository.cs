using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Identity Provider Repository component within the identity, billing, or system layers.
/// </summary>
public class IdentityProviderRepository
    : Repository<IdentityProvider, Guid>,
        IIdentityProviderRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="IdentityProviderRepository"/>.
    /// </summary>
    public IdentityProviderRepository(IdentityDbContext context)
        : base(context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<IdentityProvider?> GetBySlugAsync(
        string slug,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(ip => ip.Slug == slug && ip.TenantId == tenantId, ct);
    }

    /// <inheritdoc />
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

    /// <inheritdoc />
    public async Task<IReadOnlyList<IdentityProvider>> GetEnabledForAdminsAsync(
        Guid? tenantId,
        string mode = "inherit",
        CancellationToken ct = default
    )
    {
        return await GetEnabledProvidersAsync(ip => ip.EnabledForAdmins, tenantId, mode, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IdentityProvider>> GetEnabledForUsersAsync(
        Guid? tenantId,
        string mode = "inherit",
        CancellationToken ct = default
    )
    {
        return await GetEnabledProvidersAsync(ip => ip.EnabledForUsers, tenantId, mode, ct);
    }

    /// <summary>
    /// Core dual-mode IdP visibility engine.
    /// "inherit": Global + tenant-specific, tenant shadows global by slug.
    /// "custom":  Only tenant-specific providers.
    /// </summary>
    private async Task<IReadOnlyList<IdentityProvider>> GetEnabledProvidersAsync(
        System.Linq.Expressions.Expression<Func<IdentityProvider, bool>> enabledFilter,
        Guid? tenantId,
        string mode,
        CancellationToken ct
    )
    {
        // If no tenant context, always return only global providers
        if (tenantId == null || mode.Equals("inherit", StringComparison.OrdinalIgnoreCase))
        {
            var all = await AsNoTracking()
                .Where(enabledFilter)
                .Where(ip => ip.IsActive && (ip.TenantId == null || ip.TenantId == tenantId))
                .ToListAsync(ct);

            // Shadow: group by slug, prefer tenant-specific over global
            var resolved = all.GroupBy(ip => ip.Slug.ToLowerInvariant())
                .Select(g =>
                    g.FirstOrDefault(ip => ip.TenantId == tenantId)
                    ?? g.First(ip => ip.TenantId == null)
                )
                .OrderBy(ip => ip.DisplayOrder)
                .ThenBy(ip => ip.Name)
                .ToList();

            return resolved;
        }
        else // mode == "custom"
        {
            // ONLY tenant-configured providers, no global fallback
            return await AsNoTracking()
                .Where(enabledFilter)
                .Where(new IdentityProviderByTenantSpec(tenantId.Value))
                .Where(ip => ip.IsActive)
                .OrderBy(ip => ip.DisplayOrder)
                .ThenBy(ip => ip.Name)
                .ToListAsync(ct);
        }
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<IdentityProvider> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().AsQueryable();

        if (tenantId.HasValue)
        {
            query = query.Where(ip => ip.TenantId == tenantId.Value);
        }
        else
        {
            query = query.Where(ip => ip.TenantId == null);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(new IdentityProviderSearchSpec(search));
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

    /// <inheritdoc />
    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(new IdentityProviderByTenantSpec(tenantId))
            .CountAsync(ct);
    }
}
