using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Expenses;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>Repository implementation for operating expenses, allocation lines, attachments, and history.</summary>
public partial class ExpenseRepository : Repository<Expense, Guid>, IExpenseRepository
{
    public ExpenseRepository(FinanceDbContext context)
        : base(context) { }

    public Task<bool> ExistsByNumberAsync(
        Guid tenantId,
        Guid legalEntityId,
        string expenseNumber,
        Guid? excludeId,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.LegalEntityId == legalEntityId
                    && e.ExpenseNumber.ToLower() == expenseNumber.ToLower()
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );

    public async Task<string> GenerateNextNumberAsync(
        Guid tenantId,
        Guid legalEntityId,
        int year,
        CancellationToken ct = default
    )
    {
        var prefix = $"EXP-{year}-";
        var existing = await Context
            .Set<Expense>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId
                && e.LegalEntityId == legalEntityId
                && e.ExpenseNumber.StartsWith(prefix)
            )
            .Select(e => e.ExpenseNumber)
            .ToListAsync(ct);

        var maxSeq = 0;
        foreach (var number in existing)
        {
            var suffix = number[prefix.Length..];
            if (int.TryParse(suffix, out var parsed) && parsed > maxSeq)
                maxSeq = parsed;
        }

        return $"{prefix}{(maxSeq + 1):D5}";
    }

    public async Task<IReadOnlyList<ExpenseLine>> GetLinesAsync(
        Guid tenantId,
        Guid expenseId,
        CancellationToken ct = default
    ) =>
        await Context
            .Set<ExpenseLine>()
            .AsNoTracking()
            .Where(l => l.TenantId == tenantId && l.ExpenseId == expenseId && !l.IsDeleted)
            .OrderBy(l => l.LineNumber)
            .ToListAsync(ct);

    public async Task ReplaceLinesAsync(
        Guid tenantId,
        Guid expenseId,
        IReadOnlyList<ExpenseLine> lines,
        CancellationToken ct = default
    )
    {
        var existing = await Context
            .Set<ExpenseLine>()
            .Where(l => l.TenantId == tenantId && l.ExpenseId == expenseId)
            .ToListAsync(ct);
        if (existing.Count > 0)
            Context.Set<ExpenseLine>().RemoveRange(existing);

        await Context.Set<ExpenseLine>().AddRangeAsync(lines, ct);
    }

    public async Task<IReadOnlyList<ExpenseAttachment>> GetAttachmentsAsync(
        Guid tenantId,
        Guid expenseId,
        CancellationToken ct = default
    ) =>
        await Context
            .Set<ExpenseAttachment>()
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && a.ExpenseId == expenseId && !a.IsDeleted)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(ct);

    public Task<ExpenseAttachment?> GetAttachmentByIdAsync(
        Guid tenantId,
        Guid expenseId,
        Guid attachmentId,
        CancellationToken ct = default
    ) =>
        Context
            .Set<ExpenseAttachment>()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == tenantId
                    && a.ExpenseId == expenseId
                    && a.Id == attachmentId
                    && !a.IsDeleted,
                ct
            );

    public async Task AddAttachmentAsync(
        ExpenseAttachment attachment,
        CancellationToken ct = default
    ) => await Context.Set<ExpenseAttachment>().AddAsync(attachment, ct);

    public void RemoveAttachment(ExpenseAttachment attachment) =>
        Context.Set<ExpenseAttachment>().Remove(attachment);

    public async Task<IReadOnlyList<ExpenseHistory>> GetHistoryAsync(
        Guid tenantId,
        Guid expenseId,
        CancellationToken ct = default
    ) =>
        await Context
            .Set<ExpenseHistory>()
            .AsNoTracking()
            .Where(h => h.TenantId == tenantId && h.ExpenseId == expenseId && !h.IsDeleted)
            .OrderByDescending(h => h.OccurredAtUtc)
            .ThenByDescending(h => h.CreatedAt)
            .ToListAsync(ct);

    public async Task AddHistoryAsync(ExpenseHistory history, CancellationToken ct = default) =>
        await Context.Set<ExpenseHistory>().AddAsync(history, ct);
}
