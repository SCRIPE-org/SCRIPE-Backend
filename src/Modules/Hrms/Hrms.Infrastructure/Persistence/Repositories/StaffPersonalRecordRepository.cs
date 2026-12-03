using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class StaffPersonalRecordRepository
    : Repository<StaffPersonalRecord, Guid>,
        IStaffPersonalRecordRepository
{
    public StaffPersonalRecordRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<StaffPersonalRecord?> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<StaffPersonalRecord>()
            .FirstOrDefaultAsync(r => r.StaffMemberId == staffMemberId, ct);
    }

    public async Task<bool> ExistsForStaffMemberAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<StaffPersonalRecord>()
            .AsNoTracking()
            .AnyAsync(r => r.StaffMemberId == staffMemberId, ct);
    }

    public async Task<bool> ExistsByNationalIdAsync(
        Guid tenantId,
        string nationalId,
        Guid? excludeStaffMemberId = null,
        CancellationToken ct = default
    )
    {
        var trimmed = nationalId.Trim();
        var query = Context
            .Set<StaffPersonalRecord>()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.TenantId == tenantId && r.NationalId == trimmed);

        if (excludeStaffMemberId.HasValue)
        {
            query = query.Where(r => r.StaffMemberId != excludeStaffMemberId.Value);
        }

        return await query.AnyAsync(ct);
    }
}
