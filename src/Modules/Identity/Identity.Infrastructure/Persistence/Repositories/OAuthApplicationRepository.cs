using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the O Auth Application Repository component within the identity, billing, or system layers.
/// </summary>
public class OAuthApplicationRepository
    : Repository<OAuthApplication, Guid>,
        IOAuthApplicationRepository
{
    private readonly IdentityDbContext _context;

    public OAuthApplicationRepository(IdentityDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<OAuthApplication?> GetByClientIdAsync(
        string clientId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking().FirstOrDefaultAsync(oa => oa.ClientId == clientId, ct);
    }

    public async Task<OAuthApplication?> GetBySamlSpEntityIdAsync(
        string entityId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking().FirstOrDefaultAsync(oa => oa.SamlSpEntityId == entityId, ct);
    }

    public async Task<bool> ClientIdExistsAsync(string clientId, CancellationToken ct = default)
    {
        return await AsNoTracking().AnyAsync(oa => oa.ClientId == clientId, ct);
    }

    public async Task<(IReadOnlyList<OAuthApplication> Items, int TotalCount)> GetPagedAsync(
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
            query = query.Where(oa => oa.TenantId == tenantId.Value);
        }
        else
        {
            query = query.Where(oa => oa.TenantId == null);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(new OAuthAppSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(oa => oa.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(new OAuthAppByTenantSpec(tenantId))
            .CountAsync(ct);
    }
}
