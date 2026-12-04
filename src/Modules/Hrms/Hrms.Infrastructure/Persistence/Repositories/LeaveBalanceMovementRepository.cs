using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class LeaveBalanceMovementRepository
    : Repository<LeaveBalanceMovement, Guid>,
        ILeaveBalanceMovementRepository
{
    public LeaveBalanceMovementRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<LeaveBalanceMovement>> GetByBalanceIdAsync(
        Guid leaveBalanceId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new NotDeletedSpec<LeaveBalanceMovement>())
            .Where(x => x.LeaveBalanceId == leaveBalanceId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LeaveBalanceMovement>> GetByStaffAndYearAsync(
        Guid staffMemberId,
        int year,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new NotDeletedSpec<LeaveBalanceMovement>())
            .Where(x => x.StaffMemberId == staffMemberId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);
    }

    public Task<LeaveBalanceMovement?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    )
    {
        return AsNoTracking()
            .Where(new NotDeletedSpec<LeaveBalanceMovement>())
            .FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);
    }
}
