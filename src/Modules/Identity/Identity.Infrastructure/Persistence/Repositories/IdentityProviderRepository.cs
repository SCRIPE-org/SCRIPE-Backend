using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Identity Provider Repository component within the identity, billing, or system layers.
/// </summary>
/// <remarks>
/// Identity providers are read in anonymous (pre-login) and cross-scope (platform user managing a
/// tenant, tenant user reading inherited global providers) contexts where the ambient EF tenant
/// query filter (<c>TenantId == CurrentTenantId</c>) would hide legitimate rows. Every query here
/// therefore bypasses the ambient filter and applies an explicit <c>TenantId</c> predicate plus
/// soft-delete filtering. Callers that mutate by id MUST verify ownership of the returned row.
/// </remarks>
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

    private IQueryable<IdentityProvider> Unfiltered() =>
        _context.Set<IdentityProvider>().IgnoreQueryFilters().Where(ip => !ip.IsDeleted);

    /// <inheritdoc />
    public override async Task<IdentityProvider?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await Unfiltered().FirstOrDefaultAsync(ip => ip.Id == id, ct);
    }

    /// <summary>
    /// Retrieves an identity provider by ID under an explicit pre-authentication RLS elevation scope.
    /// Must be invoked exclusively from unauthenticated SSO initiation/callback paths.
    /// </summary>
    public async Task<IdentityProvider?> GetByIdForPreAuthAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "IdentityProviderRepository.GetByIdForPreAuth"
        );
        return await Unfiltered().FirstOrDefaultAsync(ip => ip.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<IdentityProvider?> GetBySlugAsync(
        string slug,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "IdentityProviderRepository.GetBySlug"
        );
        var query = Unfiltered().AsNoTracking().Where(ip => ip.Slug == slug);
        query = tenantId.HasValue
            ? query.Where(ip => ip.TenantId == tenantId.Value)
            : query.Where(ip => ip.TenantId == null);
        return await query.FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> SlugExistsAsync(
        string slug,
        Guid? tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // Soft-deleted rows are intentionally INCLUDED: the unique (Slug, TenantId) index has no
        // IsDeleted filter, so a soft-deleted row still blocks slug reuse at the database level.
        var query = _context
            .Set<IdentityProvider>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ip => ip.Slug == slug);

        query = tenantId.HasValue
            ? query.Where(ip => ip.TenantId == tenantId.Value)
            : query.Where(ip => ip.TenantId == null);

        if (excludeId.HasValue)
        {
            query = query.Where(ip => ip.Id != excludeId.Value);
        }

        return await query.AnyAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IdentityProvider>> GetEnabledForOperationalUsersAsync(
        Guid? tenantId,
        string mode = "inherit",
        CancellationToken ct = default
    )
    {
        return await GetEnabledProvidersAsync(ip => ip.EnabledForOperationalUsers, tenantId, mode, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IdentityProvider>> GetEnabledForCustomerAccountsAsync(
        Guid? tenantId,
        string mode = "inherit",
        CancellationToken ct = default
    )
    {
        return await GetEnabledProvidersAsync(
            ip => ip.EnabledForCustomerAccounts,
            tenantId,
            mode,
            ct
        );
    }

    /// <summary>
    /// Core dual-mode IdP visibility engine.
    /// No tenant: only global providers (<c>TenantId == null</c>).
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
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "IdentityProviderRepository.GetEnabledProviders"
        );
        var baseQuery = Unfiltered().AsNoTracking().Where(enabledFilter).Where(ip => ip.IsActive);

        if (!tenantId.HasValue)
        {
            return await baseQuery
                .Where(ip => ip.TenantId == null)
                .OrderBy(ip => ip.DisplayOrder)
                .ThenBy(ip => ip.Name)
                .ToListAsync(ct);
        }

        var tid = tenantId.Value;

        if (mode.Equals("custom", StringComparison.OrdinalIgnoreCase))
        {
            // ONLY tenant-configured providers, no global fallback
            return await baseQuery
                .Where(ip => ip.TenantId == tid)
                .OrderBy(ip => ip.DisplayOrder)
                .ThenBy(ip => ip.Name)
                .ToListAsync(ct);
        }

        // "inherit" (default for any unknown mode value): global + tenant, tenant shadows global by slug.
        var all = await baseQuery
            .Where(ip => ip.TenantId == null || ip.TenantId == tid)
            .ToListAsync(ct);

        return all.GroupBy(ip => ip.Slug.ToLowerInvariant())
            .Select(g => g.FirstOrDefault(ip => ip.TenantId == tid) ?? g.First())
            .OrderBy(ip => ip.DisplayOrder)
            .ThenBy(ip => ip.Name)
            .ToList();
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
        var query = Unfiltered().AsNoTracking();

        query = tenantId.HasValue
            ? query.Where(ip => ip.TenantId == tenantId.Value)
            : query.Where(ip => ip.TenantId == null);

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
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.IdentityResolution,
            "IdentityProviderRepository.CountByTenantId"
        );
        return await Unfiltered().Where(ip => ip.TenantId == tenantId).CountAsync(ct);
    }
}
