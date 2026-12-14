using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>Repository contract for legal-entity scoped operating expense categories.</summary>
public interface IExpenseCategoryRepository : IRepository<ExpenseCategory, Guid>
{
    Task<bool> ExistsByCodeAsync(
        Guid tenantId,
        Guid legalEntityId,
        string code,
        Guid? excludeId,
        CancellationToken ct = default
    );

    Task<bool> HasActiveChildrenAsync(
        Guid tenantId,
        Guid categoryId,
        CancellationToken ct = default
    );

    Task<bool> IsReferencedByExpensesAsync(
        Guid tenantId,
        Guid categoryId,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<ExpenseCategory> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        Guid legalEntityId,
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<ExpenseCategory>> GetByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<ExpenseCategory>> GetAllForLegalEntityAsync(
        Guid tenantId,
        Guid legalEntityId,
        CancellationToken ct = default
    );
}
