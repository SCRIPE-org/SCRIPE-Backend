using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="CrmRecordManagerGrant"/> records.
/// </summary>
public sealed class CrmRecordManagerGrantRepository : ICrmRecordManagerGrantRepository
{
    private readonly CRMDbContext _context;

    public CrmRecordManagerGrantRepository(CRMDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CrmRecordManagerGrant>> GetAllForTenantAsync(
        Guid tenantId,
        bool includeInactive = false,
        CancellationToken ct = default
    )
    {
        var utcNow = DateTime.UtcNow;
        var query = _context
            .RecordManagerGrants.AsNoTracking()
            .Where(g => !g.IsDeleted && g.TenantId == tenantId);

        if (!includeInactive)
        {
            query = query.Where(g =>
                g.RevokedAtUtc == null && (g.ExpiresAtUtc == null || g.ExpiresAtUtc > utcNow)
            );
        }

        return await query.OrderByDescending(g => g.GrantedAtUtc).ToListAsync(ct);
    }

    public async Task<CrmRecordManagerGrant?> GetByIdAsync(
        Guid tenantId,
        Guid id,
        CancellationToken ct = default
    )
    {
        return await _context.RecordManagerGrants.FirstOrDefaultAsync(
            g => !g.IsDeleted && g.TenantId == tenantId && g.Id == id,
            ct
        );
    }

    public async Task AddAsync(CrmRecordManagerGrant grant, CancellationToken ct = default)
    {
        await _context.RecordManagerGrants.AddAsync(grant, ct);
    }
}
