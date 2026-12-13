using Core.Infrastructure.Persistence;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

public partial class JournalEntryRepository
{
    public async Task<IReadOnlyList<AccountMovementTotals>> GetPostedAccountBalancesBeforeDateAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly beforeDate,
        Guid? accountingAccountId = null,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default
    )
    {
        var entries = PostedEntries(tenantId, legalEntityId, null, null, beforeDate);
        var lines = PostedLines(tenantId, legalEntityId, accountingAccountId, branchId, departmentId);

        return await (
            from line in lines
            join entry in entries on line.JournalEntryId equals entry.Id
            group line by line.AccountingAccountId into g
            select new AccountMovementTotals(
                g.Key,
                g.Sum(x => x.DebitAmount),
                g.Sum(x => x.CreditAmount)
            )
        ).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AccountMovementTotals>> GetPostedPeriodAccountTotalsAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly? fromDate,
        DateOnly? toDate,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default
    )
    {
        var entries = PostedEntries(tenantId, legalEntityId, fromDate, toDate, null);
        var lines = PostedLines(tenantId, legalEntityId, null, branchId, departmentId);

        return await (
            from line in lines
            join entry in entries on line.JournalEntryId equals entry.Id
            group line by line.AccountingAccountId into g
            select new AccountMovementTotals(
                g.Key,
                g.Sum(x => x.DebitAmount),
                g.Sum(x => x.CreditAmount)
            )
        ).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PostedJournalLineReadModel>> GetPostedLedgerLinesAsync(
        Guid tenantId,
        Guid legalEntityId,
        Guid? accountingAccountId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default
    )
    {
        var entries = PostedEntries(tenantId, legalEntityId, fromDate, toDate, null);
        var lines = PostedLines(tenantId, legalEntityId, accountingAccountId, branchId, departmentId);

        return await (
            from line in lines
            join entry in entries on line.JournalEntryId equals entry.Id
            join period in Context.Set<AccountingPeriod>().AsNoTracking()
                on entry.AccountingPeriodId equals period.Id into periodJoin
            from period in periodJoin.DefaultIfEmpty()
            orderby entry.EntryDate, entry.PostedAt ?? entry.CreatedAt, entry.EntryNumber, line.LineNumber
            select new PostedJournalLineReadModel(
                entry.Id,
                line.Id,
                entry.AccountingPeriodId,
                period != null ? period.Code : string.Empty,
                line.AccountingAccountId,
                entry.EntryNumber,
                entry.EntryDate,
                entry.PostedAt,
                entry.CreatedAt,
                entry.Description,
                line.Description,
                entry.CurrencyCode,
                entry.Reference,
                entry.SourceModule,
                entry.SourceReference,
                entry.Status,
                line.LineNumber,
                line.BranchId,
                line.DepartmentId,
                line.DebitAmount,
                line.CreditAmount
            )
        ).ToListAsync(ct);
    }

    private IQueryable<JournalEntry> PostedEntries(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly? fromDate,
        DateOnly? toDate,
        DateOnly? beforeDate
    )
    {
        var q = AsNoTracking().Where(e =>
            e.TenantId == tenantId
            && e.LegalEntityId == legalEntityId
            && !e.IsDeleted
            && (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed)
        );
        if (fromDate.HasValue) q = q.Where(e => e.EntryDate >= fromDate.Value);
        if (toDate.HasValue) q = q.Where(e => e.EntryDate <= toDate.Value);
        if (beforeDate.HasValue) q = q.Where(e => e.EntryDate < beforeDate.Value);
        return q;
    }

    private IQueryable<JournalEntryLine> PostedLines(
        Guid tenantId,
        Guid legalEntityId,
        Guid? accountingAccountId,
        Guid? branchId,
        Guid? departmentId
    )
    {
        var q = Context
            .Set<JournalEntryLine>()
            .AsNoTracking()
            .Where(l => l.TenantId == tenantId && l.LegalEntityId == legalEntityId && !l.IsDeleted);
        if (accountingAccountId.HasValue) q = q.Where(l => l.AccountingAccountId == accountingAccountId.Value);
        if (branchId.HasValue) q = q.Where(l => l.BranchId == branchId.Value);
        if (departmentId.HasValue) q = q.Where(l => l.DepartmentId == departmentId.Value);
        return q;
    }
}
