
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Append-only repository for <see cref="LeadCommunicationLog"/> email audit records.
/// </summary>
public sealed class LeadCommunicationLogRepository : ILeadCommunicationLogRepository
{
    private readonly EntitlementsDbContext _db;

    public LeadCommunicationLogRepository(EntitlementsDbContext db) => _db = db;

    public async Task AddAsync(LeadCommunicationLog log, CancellationToken ct = default)
    {
        await _db.LeadCommunicationLogs.AddAsync(log, ct);
        // Caller saves via IEntitlementsUnitOfWork.SaveChangesAsync()
    }

    public async Task<IReadOnlyList<LeadCommunicationLog>> GetByLeadIdAsync(
        Guid leadId,
        CancellationToken ct = default)
        => await _db.LeadCommunicationLogs
            .AsNoTracking()
            .Where(x => x.LeadId == leadId)
            .OrderByDescending(x => x.SentAt)
            .ToListAsync(ct);
}
