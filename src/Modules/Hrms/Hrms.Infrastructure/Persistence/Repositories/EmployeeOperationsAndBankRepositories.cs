using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public sealed class EmployeeAdvanceRepository(HrmsDbContext db) : IEmployeeAdvanceRepository
{
    public Task<EmployeeAdvance?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.EmployeeAdvances
            .Include(a => a.StaffMember)
            .Include(a => a.Repayments.OrderBy(r => r.InstallmentNumber))
            .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted, ct);

    public Task<int> GetCountAsync(CancellationToken ct = default) =>
        db.EmployeeAdvances.CountAsync(ct);

    public async Task<IReadOnlyList<EmployeeAdvance>> ListAsync(
        Guid? staffMemberId = null,
        EmployeeAdvanceStatus? status = null,
        CancellationToken ct = default
    )
    {
        var query = db.EmployeeAdvances
            .Include(a => a.StaffMember)
            .Include(a => a.Repayments.OrderBy(r => r.InstallmentNumber))
            .Where(a => !a.IsDeleted);
        if (staffMemberId.HasValue)
            query = query.Where(a => a.StaffMemberId == staffMemberId.Value);
        if (status.HasValue)
            query = query.Where(a => a.Status == status.Value);
        return await query.OrderByDescending(a => a.CreatedAt).AsNoTracking().ToListAsync(ct);
    }

    public async Task<IReadOnlyList<EmployeeAdvanceRepayment>> GetDueRepaymentsForPeriodAsync(
        IReadOnlyCollection<Guid> staffIds,
        int year,
        int month,
        CancellationToken ct = default
    ) =>
        await db.EmployeeAdvanceRepayments
            .Include(r => r.Advance)
            .Where(r =>
                staffIds.Contains(r.Advance.StaffMemberId)
                && !r.IsDeleted
                && !r.Advance.IsDeleted
                && r.DueYear == year
                && r.DueMonth == month
                && r.Status == AdvanceRepaymentStatus.Scheduled
                && (
                    r.Advance.Status == EmployeeAdvanceStatus.Disbursed
                    || r.Advance.Status == EmployeeAdvanceStatus.Repaying
                )
            )
            .ToListAsync(ct);

    public async Task<IReadOnlyList<EmployeeAdvanceRepayment>> GetRepaymentsByPayrollRunIdAsync(
        Guid payrollRunId,
        CancellationToken ct = default
    ) =>
        await db.EmployeeAdvanceRepayments
            .Include(r => r.Advance)
            .Where(r => r.PayrollRunId == payrollRunId && !r.IsDeleted)
            .ToListAsync(ct);

    public async Task AddAsync(EmployeeAdvance advance, CancellationToken ct = default) =>
        await db.EmployeeAdvances.AddAsync(advance, ct);

    public async Task AddRepaymentsAsync(
        IEnumerable<EmployeeAdvanceRepayment> repayments,
        CancellationToken ct = default
    ) => await db.EmployeeAdvanceRepayments.AddRangeAsync(repayments, ct);

    public Task UpdateAsync(EmployeeAdvance advance, CancellationToken ct = default)
    {
        db.EmployeeAdvances.Update(advance);
        return Task.CompletedTask;
    }

    public Task UpdateRepaymentAsync(
        EmployeeAdvanceRepayment repayment,
        CancellationToken ct = default
    )
    {
        db.EmployeeAdvanceRepayments.Update(repayment);
        return Task.CompletedTask;
    }
}

public sealed class EmployeePenaltyRepository(HrmsDbContext db) : IEmployeePenaltyRepository
{
    public Task<EmployeePenalty?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.EmployeePenalties
            .Include(p => p.StaffMember)
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);

    public Task<int> GetCountAsync(CancellationToken ct = default) =>
        db.EmployeePenalties.CountAsync(ct);

    public async Task<IReadOnlyList<EmployeePenalty>> ListAsync(
        Guid? staffMemberId = null,
        EmployeePenaltyStatus? status = null,
        int? applyYear = null,
        int? applyMonth = null,
        CancellationToken ct = default
    )
    {
        var query = db.EmployeePenalties
            .Include(p => p.StaffMember)
            .Where(p => !p.IsDeleted);
        if (staffMemberId.HasValue)
            query = query.Where(p => p.StaffMemberId == staffMemberId.Value);
        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);
        if (applyYear.HasValue)
            query = query.Where(p => p.ApplyYear == applyYear.Value);
        if (applyMonth.HasValue)
            query = query.Where(p => p.ApplyMonth == applyMonth.Value);
        return await query.OrderByDescending(p => p.IncidentDate).AsNoTracking().ToListAsync(ct);
    }

    public async Task<IReadOnlyList<EmployeePenalty>> GetApprovedForPayrollPeriodAsync(
        IReadOnlyCollection<Guid> staffIds,
        int year,
        int month,
        CancellationToken ct = default
    ) =>
        await db.EmployeePenalties
            .Where(p =>
                staffIds.Contains(p.StaffMemberId)
                && !p.IsDeleted
                && p.ApplyYear == year
                && p.ApplyMonth == month
                && p.Status == EmployeePenaltyStatus.Approved
                && p.PenaltyType != EmployeePenaltyType.WarningOnly
                && p.Amount > 0m
                && p.PayrollRunId == null
            )
            .ToListAsync(ct);

    public async Task AddAsync(EmployeePenalty penalty, CancellationToken ct = default) =>
        await db.EmployeePenalties.AddAsync(penalty, ct);

    public Task UpdateAsync(EmployeePenalty penalty, CancellationToken ct = default)
    {
        db.EmployeePenalties.Update(penalty);
        return Task.CompletedTask;
    }
}

public sealed class EmployeeCustodyRepository(HrmsDbContext db) : IEmployeeCustodyRepository
{
    public Task<EmployeeCustody?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.EmployeeCustody
            .Include(c => c.StaffMember)
            .Include(c => c.Project)
            .Include(c => c.ConstructionSite)
            .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted, ct);

    public Task<int> GetCountAsync(CancellationToken ct = default) =>
        db.EmployeeCustody.CountAsync(ct);

    public async Task<IReadOnlyList<EmployeeCustody>> ListAsync(
        Guid? staffMemberId = null,
        Guid? projectId = null,
        EmployeeCustodyStatus? status = null,
        bool? outstandingOnly = null,
        CancellationToken ct = default
    )
    {
        var query = db.EmployeeCustody
            .Include(c => c.StaffMember)
            .Include(c => c.Project)
            .Include(c => c.ConstructionSite)
            .Where(c => !c.IsDeleted);
        if (staffMemberId.HasValue)
            query = query.Where(c => c.StaffMemberId == staffMemberId.Value);
        if (projectId.HasValue)
            query = query.Where(c => c.ProjectId == projectId.Value);
        if (status.HasValue)
            query = query.Where(c => c.Status == status.Value);
        if (outstandingOnly == true)
            query = query.Where(c => c.Status == EmployeeCustodyStatus.Issued);
        return await query.OrderByDescending(c => c.IssuedDate).AsNoTracking().ToListAsync(ct);
    }

    public async Task AddAsync(EmployeeCustody custody, CancellationToken ct = default) =>
        await db.EmployeeCustody.AddAsync(custody, ct);

    public Task UpdateAsync(EmployeeCustody custody, CancellationToken ct = default)
    {
        db.EmployeeCustody.Update(custody);
        return Task.CompletedTask;
    }
}

public sealed class PayrollBankPaymentRepository(HrmsDbContext db) : IPayrollBankPaymentRepository
{
    public Task<PayrollBankPaymentBatch?> GetBatchByIdAsync(Guid id, CancellationToken ct = default) =>
        db.PayrollBankPaymentBatches
            .Include(b => b.PayrollRun)
            .Include(b => b.PayrollPeriod)
            .Include(b => b.Items.Where(i => !i.IsDeleted).OrderBy(i => i.EmployeeCode))
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted, ct);

    public Task<PayrollBankPaymentBatch?> GetActiveBatchByPayrollRunIdAsync(
        Guid payrollRunId,
        CancellationToken ct = default
    ) =>
        db.PayrollBankPaymentBatches
            .FirstOrDefaultAsync(
                b =>
                    b.PayrollRunId == payrollRunId
                    && !b.IsDeleted
                    && b.Status != BankPaymentBatchStatus.Voided,
                ct
            );

    public Task<int> GetBatchCountAsync(CancellationToken ct = default) =>
        db.PayrollBankPaymentBatches.CountAsync(ct);

    public async Task<IReadOnlyList<PayrollBankPaymentBatch>> ListBatchesAsync(
        CancellationToken ct = default
    ) =>
        await db.PayrollBankPaymentBatches
            .Include(b => b.PayrollRun)
            .Include(b => b.PayrollPeriod)
            .Where(b => !b.IsDeleted)
            .OrderByDescending(b => b.GeneratedAtUtc)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task AddBatchAsync(PayrollBankPaymentBatch batch, CancellationToken ct = default) =>
        await db.PayrollBankPaymentBatches.AddAsync(batch, ct);

    public Task UpdateBatchAsync(PayrollBankPaymentBatch batch, CancellationToken ct = default)
    {
        db.PayrollBankPaymentBatches.Update(batch);
        return Task.CompletedTask;
    }
}
