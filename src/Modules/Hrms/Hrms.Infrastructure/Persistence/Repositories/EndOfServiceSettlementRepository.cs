using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public sealed class EndOfServiceSettlementRepository(HrmsDbContext db)
    : IEndOfServiceSettlementRepository
{
    public Task<EndOfServiceSettlement?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.EndOfServiceSettlements
            .Include(s => s.StaffMember)
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);

    public Task<EndOfServiceSettlement?> GetActiveByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    ) =>
        db.EndOfServiceSettlements
            .FirstOrDefaultAsync(
                s =>
                    s.StaffMemberId == staffMemberId
                    && !s.IsDeleted
                    && s.Status != EndOfServiceStatus.Cancelled,
                ct
            );

    public Task<int> GetCountAsync(CancellationToken ct = default) =>
        db.EndOfServiceSettlements.CountAsync(ct);

    public async Task<IReadOnlyList<EndOfServiceSettlement>> ListAsync(
        Guid? staffMemberId = null,
        EndOfServiceStatus? status = null,
        CancellationToken ct = default
    )
    {
        var query = db.EndOfServiceSettlements
            .Include(s => s.StaffMember)
            .Where(s => !s.IsDeleted);
        if (staffMemberId.HasValue)
            query = query.Where(s => s.StaffMemberId == staffMemberId.Value);
        if (status.HasValue)
            query = query.Where(s => s.Status == status.Value);
        return await query.OrderByDescending(s => s.TerminationDate).AsNoTracking().ToListAsync(ct);
    }

    public async Task AddAsync(EndOfServiceSettlement settlement, CancellationToken ct = default) =>
        await db.EndOfServiceSettlements.AddAsync(settlement, ct);

    public Task UpdateAsync(EndOfServiceSettlement settlement, CancellationToken ct = default)
    {
        db.EndOfServiceSettlements.Update(settlement);
        return Task.CompletedTask;
    }
}
