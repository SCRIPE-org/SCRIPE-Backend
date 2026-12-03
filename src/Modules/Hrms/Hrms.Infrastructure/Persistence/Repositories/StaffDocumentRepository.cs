using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class StaffDocumentRepository : Repository<StaffDocument, Guid>, IStaffDocumentRepository
{
    public StaffDocumentRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<StaffDocument>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<StaffDocument>()
            .AsNoTracking()
            .Where(d => d.StaffMemberId == staffMemberId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<StaffDocument>> GetExpiringDocumentsAsync(
        Guid? tenantId,
        int withinDays,
        CancellationToken ct = default
    )
    {
        var today = DateTime.UtcNow.Date;
        var threshold = today.AddDays(withinDays);

        return await Context
            .Set<StaffDocument>()
            .AsNoTracking()
            .Where(d =>
                d.ExpiryDate.HasValue
                && d.ExpiryDate.Value >= today
                && d.ExpiryDate.Value <= threshold
            )
            .OrderBy(d => d.ExpiryDate)
            .ToListAsync(ct);
    }
}
