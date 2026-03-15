using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for TenantDomain entity.
/// Handles domain lookups, existence checks, and quota counting.
/// </summary>
public class TenantDomainRepository : Repository<TenantDomain, Guid>, ITenantDomainRepository
{
    public TenantDomainRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<TenantDomain?> GetByDomainAsync(string domain, CancellationToken ct = default)
    {
        var normalized = domain.Trim().ToLowerInvariant();
        return await AsNoTracking()
            .Include(d => d.Tenant)
                .ThenInclude(t => t.Settings)
            .FirstOrDefaultAsync(d =>
                d.Domain.ToLower() == normalized
                && !d.Tenant.IsDeleted, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantDomain>> GetByTenantIdAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(d => d.TenantId == tenantId)
            .OrderByDescending(d => d.IsPrimary)
            .ThenBy(d => d.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> DomainExistsAsync(
        string domain, Guid? excludeId = null, CancellationToken ct = default)
    {
        var normalized = domain.Trim().ToLowerInvariant();
        return await AsNoTracking()
            .AnyAsync(d =>
                d.Domain.ToLower() == normalized
                && (!excludeId.HasValue || d.Id != excludeId.Value), ct);
    }

    /// <inheritdoc />
    public async Task<int> CountCustomDomainsAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .CountAsync(d => d.TenantId == tenantId && d.Type == "custom", ct);
    }
}
