using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class PayrollPeriodRepository : Repository<PayrollPeriod, Guid>, IPayrollPeriodRepository
{
    public PayrollPeriodRepository(HrmsDbContext context)
        : base(context) { }

    public new async Task<PayrollPeriod?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await Context
            .Set<PayrollPeriod>()
            .Include(p => p.PayrollRuns)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<PayrollPeriod?> GetByYearAndMonthAsync(
        int year,
        int month,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<PayrollPeriod>()
            .Include(p => p.PayrollRuns)
            .FirstOrDefaultAsync(p => p.Year == year && p.Month == month, ct);
    }

    public async Task<IReadOnlyList<PayrollPeriod>> ListAsync(CancellationToken ct = default)
    {
        return await Context
            .Set<PayrollPeriod>()
            .AsNoTracking()
            .Include(p => p.PayrollRuns)
            .OrderByDescending(p => p.Year)
            .ThenByDescending(p => p.Month)
            .ToListAsync(ct);
    }

    public new async Task AddAsync(PayrollPeriod entity, CancellationToken ct = default)
    {
        await Context.Set<PayrollPeriod>().AddAsync(entity, ct);
    }

    public Task UpdateAsync(PayrollPeriod entity, CancellationToken ct = default)
    {
        Context.Set<PayrollPeriod>().Update(entity);
        return Task.CompletedTask;
    }
}
