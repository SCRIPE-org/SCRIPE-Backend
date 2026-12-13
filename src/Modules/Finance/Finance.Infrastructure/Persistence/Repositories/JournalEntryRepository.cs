using Core.Infrastructure.Persistence;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>Repository implementation for double-entry journal headers and lines.</summary>
public partial class JournalEntryRepository : Repository<JournalEntry, Guid>, IJournalEntryRepository
{
    public JournalEntryRepository(FinanceDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<JournalEntry> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        Guid legalEntityId,
        int page,
        int pageSize,
        string? search,
        Guid? accountingPeriodId,
        JournalEntryStatus? status,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(e => e.TenantId == tenantId && e.LegalEntityId == legalEntityId && !e.IsDeleted);

        if (accountingPeriodId.HasValue)
            query = query.Where(e => e.AccountingPeriodId == accountingPeriodId.Value);

        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(e =>
                e.EntryNumber.ToLower().Contains(term)
                || e.Description.ToLower().Contains(term)
                || (e.Reference != null && e.Reference.ToLower().Contains(term))
            );
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.EntryDate)
            .ThenByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<JournalEntryLine>> GetLinesAsync(
        Guid tenantId,
        Guid journalEntryId,
        CancellationToken ct = default
    ) =>
        await Context
            .Set<JournalEntryLine>()
            .AsNoTracking()
            .Where(l =>
                l.TenantId == tenantId && l.JournalEntryId == journalEntryId && !l.IsDeleted
            )
            .OrderBy(l => l.LineNumber)
            .ToListAsync(ct);

    public Task<bool> ExistsByNumberAsync(
        Guid tenantId,
        Guid legalEntityId,
        string entryNumber,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.LegalEntityId == legalEntityId
                    && !e.IsDeleted
                    && e.EntryNumber.ToLower() == entryNumber.ToLower()
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );

    public Task<bool> HasLinesForAccountAsync(
        Guid tenantId,
        Guid accountingAccountId,
        CancellationToken ct = default
    ) =>
        Context
            .Set<JournalEntryLine>()
            .AsNoTracking()
            .AnyAsync(
                l =>
                    l.TenantId == tenantId
                    && l.AccountingAccountId == accountingAccountId
                    && !l.IsDeleted,
                ct
            );

    public Task<bool> HasPostedLinesForAccountAsync(
        Guid tenantId,
        Guid accountingAccountId,
        CancellationToken ct = default
    ) =>
        (
            from line in Context.Set<JournalEntryLine>().AsNoTracking()
            join entry in Context.Set<JournalEntry>().AsNoTracking()
                on line.JournalEntryId equals entry.Id
            where
                line.TenantId == tenantId
                && line.AccountingAccountId == accountingAccountId
                && !line.IsDeleted
                && entry.TenantId == tenantId
                && !entry.IsDeleted
                && (
                    entry.Status == JournalEntryStatus.Posted
                    || entry.Status == JournalEntryStatus.Reversed
                )
            select line.Id
        ).AnyAsync(ct);

    public Task<bool> HasEntriesForPeriodAsync(
        Guid tenantId,
        Guid accountingPeriodId,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.AccountingPeriodId == accountingPeriodId
                    && !e.IsDeleted,
                ct
            );

    public Task<bool> HasUnpostedEntriesForPeriodAsync(
        Guid tenantId,
        Guid accountingPeriodId,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.AccountingPeriodId == accountingPeriodId
                    && !e.IsDeleted
                    && (
                        e.Status == JournalEntryStatus.Draft
                        || e.Status == JournalEntryStatus.Approved
                    ),
                ct
            );

    public Task<bool> ExistsPostedBySourceAsync(
        Guid tenantId,
        Guid legalEntityId,
        string sourceModule,
        string sourceReference,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.LegalEntityId == legalEntityId
                    && !e.IsDeleted
                    && (!excludeId.HasValue || e.Id != excludeId.Value)
                    && e.SourceModule == sourceModule
                    && e.SourceReference == sourceReference
                    && (
                        e.Status == JournalEntryStatus.Posted
                        || e.Status == JournalEntryStatus.Reversed
                    ),
                ct
            );

    public Task AddLinesAsync(IEnumerable<JournalEntryLine> lines, CancellationToken ct = default) =>
        Context.Set<JournalEntryLine>().AddRangeAsync(lines, ct);

    public async Task ReplaceLinesAsync(
        Guid tenantId,
        Guid journalEntryId,
        IReadOnlyList<JournalEntryLine> newLines,
        CancellationToken ct = default
    )
    {
        var existing = await Context
            .Set<JournalEntryLine>()
            .Where(l => l.TenantId == tenantId && l.JournalEntryId == journalEntryId)
            .OrderBy(l => l.LineNumber)
            .ToListAsync(ct);

        var sharedCount = Math.Min(existing.Count, newLines.Count);
        for (var i = 0; i < sharedCount; i++)
        {
            var target = existing[i];
            var source = newLines[i];
            target.AccountingAccountId = source.AccountingAccountId;
            target.LegalEntityId = source.LegalEntityId;
            target.BranchId = source.BranchId;
            target.DepartmentId = source.DepartmentId;
            target.LineNumber = source.LineNumber;
            target.Description = source.Description;
            target.DebitAmount = source.DebitAmount;
            target.CreditAmount = source.CreditAmount;
            target.IsDeleted = false;
            target.Version++;
        }

        if (existing.Count > sharedCount)
        {
            Context.Set<JournalEntryLine>().RemoveRange(existing.Skip(sharedCount));
        }

        if (newLines.Count > sharedCount)
        {
            await Context.Set<JournalEntryLine>().AddRangeAsync(newLines.Skip(sharedCount), ct);
        }
    }

    public async Task MarkLinesDeletedAsync(
        Guid tenantId,
        Guid journalEntryId,
        CancellationToken ct = default
    )
    {
        var existing = await Context
            .Set<JournalEntryLine>()
            .Where(l => l.TenantId == tenantId && l.JournalEntryId == journalEntryId && !l.IsDeleted)
            .ToListAsync(ct);
        foreach (var line in existing)
        {
            line.IsDeleted = true;
            line.Version++;
        }
    }
}
