using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class PayrollRunRepository : Repository<PayrollRun, Guid>, IPayrollRunRepository
{
    public PayrollRunRepository(HrmsDbContext context)
        : base(context) { }

    public new async Task<PayrollRun?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await Context
            .Set<PayrollRun>()
            .Include(r => r.PayrollPeriod)
            .Include(r => r.EmployeeResults)
                .ThenInclude(e => e.StaffMember)
            .Include(r => r.EmployeeResults)
                .ThenInclude(e => e.LineItems)
            .FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<PayrollRun?> GetLatestDraftByPeriodIdAsync(
        Guid periodId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<PayrollRun>()
            .Include(r => r.PayrollPeriod)
            .Include(r => r.EmployeeResults)
                .ThenInclude(e => e.StaffMember)
            .Include(r => r.EmployeeResults)
                .ThenInclude(e => e.LineItems)
            .Where(r => r.PayrollPeriodId == periodId && r.Status != PayrollRunStatus.Finalized)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<PayrollRun>> ListRunsAsync(
        Guid? periodId = null,
        CancellationToken ct = default
    )
    {
        var query = Context
            .Set<PayrollRun>()
            .AsNoTracking()
            .Include(r => r.PayrollPeriod)
            .AsQueryable();

        if (periodId.HasValue && periodId.Value != Guid.Empty)
        {
            query = query.Where(r => r.PayrollPeriodId == periodId.Value);
        }

        return await query
            .OrderByDescending(r => r.RunDate)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<int> GetRunCountForPeriodAsync(Guid periodId, CancellationToken ct = default)
    {
        return await Context.Set<PayrollRun>().CountAsync(r => r.PayrollPeriodId == periodId, ct);
    }

    public async Task<PayrollEmployeeResult?> GetEmployeeResultByIdAsync(
        Guid resultId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<PayrollEmployeeResult>()
            .Include(e => e.StaffMember)
            .Include(e => e.LineItems)
            .Include(e => e.PayrollRun)
                .ThenInclude(r => r!.PayrollPeriod)
            .FirstOrDefaultAsync(e => e.Id == resultId, ct);
    }

    public async Task<IReadOnlyList<PayrollEmployeeResult>> GetEmployeeResultsByRunIdAsync(
        Guid runId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<PayrollEmployeeResult>()
            .AsNoTracking()
            .Include(e => e.StaffMember)
            .Include(e => e.LineItems)
            .Where(e => e.PayrollRunId == runId)
            .OrderBy(e => e.StaffMember != null ? e.StaffMember.FirstName : string.Empty)
            .ToListAsync(ct);
    }

    public async Task AddRunAsync(PayrollRun run, CancellationToken ct = default)
    {
        await Context.Set<PayrollRun>().AddAsync(run, ct);
    }

    public Task UpdateRunAsync(PayrollRun run, CancellationToken ct = default)
    {
        var runEntry = Context.Entry(run);
        if (runEntry.State == EntityState.Detached)
        {
            Context.Set<PayrollRun>().Update(run);
        }

        foreach (var empResult in run.EmployeeResults)
        {
            var empEntry = Context.Entry(empResult);
            if (empResult.CreatedAt == default)
            {
                empEntry.State = EntityState.Added;
            }
            else if (empEntry.State == EntityState.Detached)
            {
                Context.Set<PayrollEmployeeResult>().Update(empResult);
            }

            foreach (var line in empResult.LineItems)
            {
                var lineEntry = Context.Entry(line);
                if (line.CreatedAt == default)
                {
                    lineEntry.State = EntityState.Added;
                }
                else if (lineEntry.State == EntityState.Detached)
                {
                    Context.Set<PayrollLineItem>().Update(line);
                }
            }
        }

        return Task.CompletedTask;
    }

    public async Task RemoveEmployeeResultsAsync(Guid runId, CancellationToken ct = default)
    {
        var resultIds = await Context
            .Set<PayrollEmployeeResult>()
            .AsNoTracking()
            .Where(e => e.PayrollRunId == runId)
            .Select(e => e.Id)
            .ToListAsync(ct);

        if (resultIds.Count > 0)
        {
            await Context
                .Set<PayrollLineItem>()
                .Where(l => resultIds.Contains(l.PayrollEmployeeResultId))
                .ExecuteDeleteAsync(ct);

            await Context
                .Set<PayrollEmployeeResult>()
                .Where(e => e.PayrollRunId == runId)
                .ExecuteDeleteAsync(ct);
        }

        foreach (
            var entry in Context
                .ChangeTracker.Entries<PayrollLineItem>()
                .Where(e => resultIds.Contains(e.Entity.PayrollEmployeeResultId))
                .ToList()
        )
        {
            entry.State = EntityState.Detached;
        }

        foreach (
            var entry in Context
                .ChangeTracker.Entries<PayrollEmployeeResult>()
                .Where(e => e.Entity.PayrollRunId == runId)
                .ToList()
        )
        {
            entry.State = EntityState.Detached;
        }
    }
}
