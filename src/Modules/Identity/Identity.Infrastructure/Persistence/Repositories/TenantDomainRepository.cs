using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for TenantDomain entity.
/// Handles domain lookups, existence checks, and quota counting.
/// </summary>
public class TenantDomainRepository : Repository<TenantDomain, Guid>, ITenantDomainRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="TenantDomainRepository"/>.
    /// </summary>
    public TenantDomainRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<TenantDomain?> GetByDomainAsync(string domain, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(domain))
            return null;

        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "TenantDomainRepository.GetByDomain"
        );
        return await AsNoTrackingIgnoreFilters()
            .Include(d => d.Tenant)
                .ThenInclude(t => t.Settings)
            .Where(new TenantDomainByDomainSpec(domain))
            .Where(d => d.Tenant != null && !d.Tenant.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<TenantDomain?> GetActiveVerifiedByDomainAsync(
        string domain,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(domain))
            return null;

        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "TenantDomainRepository.GetActiveVerifiedByDomain"
        );
        return await AsNoTrackingIgnoreFilters()
            .Include(d => d.Tenant)
                .ThenInclude(t => t.Settings)
            .Where(new ActiveVerifiedTenantDomainByDomainSpec(domain))
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantDomain>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(new TenantDomainByTenantSpec(tenantId))
            .OrderByDescending(d => d.IsPrimary)
            .ThenBy(d => d.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> DomainExistsAsync(
        string domain,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "TenantDomainRepository.DomainExists"
        );
        var query = AsNoTrackingIgnoreFilters().Where(new TenantDomainByDomainSpec(domain));

        if (excludeId.HasValue)
        {
            query = query.Where(d => d.Id != excludeId.Value);
        }

        return await query.AnyAsync(ct);
    }

    /// <inheritdoc />
    public async Task<TenantDomain?> GetAnyByDomainAsync(
        string domain,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "TenantDomainRepository.GetAnyByDomain"
        );
        var normalized = domain.Trim().ToLowerInvariant();
        return await DbSet
            .IgnoreQueryFilters()
            .Where(d => d.Domain.ToLower() == normalized)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> CountCustomDomainsAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(new TenantDomainCustomByTenantSpec(tenantId))
            .CountAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> SoftDeleteAllForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        // GAP-M6: Soft-delete all domains for the tenant so domain names are freed.
        // Must use DbSet (tracked) — not AsNoTracking — so IsDeleted mutations persist.
        var domains = await DbSet
            .IgnoreQueryFilters()
            .Where(d => d.TenantId == tenantId && !d.IsDeleted)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var domain in domains)
        {
            domain.IsDeleted = true;
            domain.DeletedAt = now;
        }

        return domains.Count;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantDomain>> GetActiveVerifiedCustomDomainsAsync(
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "TenantDomainRepository.GetActiveVerifiedCustomDomains"
        );
        return await DbSet
            .IgnoreQueryFilters()
            .Include(d => d.Tenant)
            .Where(d =>
                d.Type != "auto"
                && d.IsVerified
                && d.IsActive
                && !d.IsDeleted
                && d.Tenant != null
                && d.Tenant.IsActive
                && !d.Tenant.IsDeleted
                && !d.Tenant.IsSuspended
            )
            .OrderBy(d => d.LastRevalidatedAt ?? d.VerifiedAt ?? d.CreatedAt)
            .ToListAsync(ct);
    }
}
