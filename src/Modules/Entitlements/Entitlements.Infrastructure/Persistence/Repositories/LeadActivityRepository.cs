
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Append-only repository for <see cref="LeadActivity"/> audit events.
/// </summary>
public class LeadActivityRepository : ILeadActivityRepository
{
    private readonly EntitlementsDbContext _db;

    public LeadActivityRepository(EntitlementsDbContext db) => _db = db;

    public async Task AddAsync(LeadActivity activity, CancellationToken ct = default)
    {
        await _db.LeadActivities.AddAsync(activity, ct);
        // Caller saves via IEntitlementsUnitOfWork.SaveChangesAsync()
    }

    public async Task<IReadOnlyList<LeadActivity>> GetByLeadIdAsync(Guid leadId, CancellationToken ct = default)
        => await _db.LeadActivities
            .AsNoTracking()
            .Where(a => a.LeadId == leadId)
            .OrderBy(a => a.OccurredAt)
            .ToListAsync(ct);
}
