using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class EmploymentLifecycleChangeRepository
    : Repository<EmploymentLifecycleChange, Guid>,
        IEmploymentLifecycleChangeRepository
{
    public EmploymentLifecycleChangeRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<EmploymentLifecycleChange>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<EmploymentLifecycleChange>()
            .AsNoTracking()
            .Where(c => c.StaffMemberId == staffMemberId)
            .OrderByDescending(c => c.EffectiveDate)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(ct);
    }
}
