using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>Repository implementation for legal-entity scoped operating expense categories.</summary>
public sealed class ExpenseCategoryRepository
    : Repository<ExpenseCategory, Guid>,
        IExpenseCategoryRepository
{
    public ExpenseCategoryRepository(FinanceDbContext context)
        : base(context) { }

    public Task<bool> ExistsByCodeAsync(
        Guid tenantId,
        Guid legalEntityId,
        string code,
        Guid? excludeId,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.LegalEntityId == legalEntityId
                    && !e.IsDeleted
                    && e.Code.ToLower() == code.ToLower()
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );

    public Task<bool> HasActiveChildrenAsync(
        Guid tenantId,
        Guid categoryId,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.ParentCategoryId == categoryId
                    && !e.IsDeleted,
                ct
            );

    public Task<bool> IsReferencedByExpensesAsync(
        Guid tenantId,
        Guid categoryId,
        CancellationToken ct = default
    ) =>
        Context
            .Set<Expense>()
            .AsNoTracking()
            .AnyAsync(
                e => e.TenantId == tenantId && e.CategoryId == categoryId && !e.IsDeleted,
                ct
            );

    public async Task<(IReadOnlyList<ExpenseCategory> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        Guid legalEntityId,
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId && e.LegalEntityId == legalEntityId && !e.IsDeleted
            );

        if (isActive.HasValue)
            query = query.Where(e => e.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(e =>
                e.Code.ToLower().Contains(term)
                || e.NameEn.ToLower().Contains(term)
                || e.NameAr.ToLower().Contains(term)
                || (e.Description != null && e.Description.ToLower().Contains(term))
            );
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderBy(e => e.Code)
            .ThenBy(e => e.NameEn)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<ExpenseCategory>> GetByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
            return [];
        return await AsNoTracking()
            .Where(e => e.TenantId == tenantId && ids.Contains(e.Id) && !e.IsDeleted)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ExpenseCategory>> GetAllForLegalEntityAsync(
        Guid tenantId,
        Guid legalEntityId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId && e.LegalEntityId == legalEntityId && !e.IsDeleted
            )
            .OrderBy(e => e.Code)
            .ThenBy(e => e.NameEn)
            .ToListAsync(ct);
}
