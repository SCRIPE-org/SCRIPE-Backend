using Finance.Domain.Entities;
using Finance.Domain.Expenses;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>Paginated directory and analytical reporting queries for operating expenses.</summary>
public partial class ExpenseRepository
{
    public async Task<FinanceScopeCandidates> GetDistinctScopeCandidatesAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var branchIds = await AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted && e.BranchId.HasValue)
            .Select(e => e.BranchId!.Value)
            .Distinct()
            .ToArrayAsync(ct);

        var departmentIds = await AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted && e.DepartmentId.HasValue)
            .Select(e => e.DepartmentId!.Value)
            .Distinct()
            .ToArrayAsync(ct);

        return new FinanceScopeCandidates(
            BranchIds: branchIds,
            DepartmentIds: departmentIds,
            SiteIds: [],
            ProfileTargets: []
        );
    }
    public async Task<(IReadOnlyList<Expense> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        Guid legalEntityId,
        int page,
        int pageSize,
        string? search,
        ExpenseStatus? status,
        ExpensePaymentStatus? paymentStatus,
        Guid? categoryId,
        Guid? branchId,
        Guid? departmentId,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        string? sortBy,
        string? sortDirection,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId && e.LegalEntityId == legalEntityId && !e.IsDeleted
            );

        if (allowedBranchIds is not null)
        {
            if (allowedBranchIds.Count == 0)
                return ([], 0);
            query = query.Where(e => e.BranchId.HasValue && allowedBranchIds.Contains(e.BranchId.Value));
        }

        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);
        if (paymentStatus.HasValue)
            query = query.Where(e => e.PaymentStatus == paymentStatus.Value);
        if (categoryId.HasValue)
            query = query.Where(e => e.CategoryId == categoryId.Value);
        if (branchId.HasValue)
            query = query.Where(e => e.BranchId == branchId.Value);
        if (departmentId.HasValue)
            query = query.Where(e => e.DepartmentId == departmentId.Value);
        if (dateFrom.HasValue)
            query = query.Where(e => e.ExpenseDate >= dateFrom.Value);
        if (dateTo.HasValue)
            query = query.Where(e => e.ExpenseDate <= dateTo.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(e =>
                e.ExpenseNumber.ToLower().Contains(term)
                || e.Description.ToLower().Contains(term)
                || (e.PayeeName != null && e.PayeeName.ToLower().Contains(term))
                || (e.ReferenceNumber != null && e.ReferenceNumber.ToLower().Contains(term))
                || (e.JournalEntryNumber != null && e.JournalEntryNumber.ToLower().Contains(term))
            );
        }

        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        query = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "expensenumber" => descending
                ? query.OrderByDescending(e => e.ExpenseNumber)
                : query.OrderBy(e => e.ExpenseNumber),
            "amount" or "totalamount" => descending
                ? query.OrderByDescending(e => e.TotalAmount).ThenByDescending(e => e.ExpenseDate)
                : query.OrderBy(e => e.TotalAmount).ThenBy(e => e.ExpenseDate),
            "status" => descending
                ? query.OrderByDescending(e => e.Status).ThenByDescending(e => e.ExpenseDate)
                : query.OrderBy(e => e.Status).ThenBy(e => e.ExpenseDate),
            _ => descending
                ? query.OrderByDescending(e => e.ExpenseDate).ThenByDescending(e => e.CreatedAt)
                : query.OrderBy(e => e.ExpenseDate).ThenBy(e => e.CreatedAt),
        };

        var totalCount = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, totalCount);
    }

    public async Task<IReadOnlyList<ExpenseReportRowReadModel>> GetReportRowsAsync(
        Guid tenantId,
        Guid? legalEntityId,
        Guid? categoryId,
        Guid? branchId,
        Guid? departmentId,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted);

        if (allowedBranchIds is not null)
        {
            if (allowedBranchIds.Count == 0)
                return [];
            query = query.Where(e => e.BranchId.HasValue && allowedBranchIds.Contains(e.BranchId.Value));
        }

        if (legalEntityId.HasValue)
            query = query.Where(e => e.LegalEntityId == legalEntityId.Value);
        if (categoryId.HasValue)
            query = query.Where(e => e.CategoryId == categoryId.Value);
        if (branchId.HasValue)
            query = query.Where(e => e.BranchId == branchId.Value);
        if (departmentId.HasValue)
            query = query.Where(e => e.DepartmentId == departmentId.Value);
        if (dateFrom.HasValue)
            query = query.Where(e => e.ExpenseDate >= dateFrom.Value);
        if (dateTo.HasValue)
            query = query.Where(e => e.ExpenseDate <= dateTo.Value);

        return await query
            .OrderByDescending(e => e.ExpenseDate)
            .ThenByDescending(e => e.ExpenseNumber)
            .Select(e => new ExpenseReportRowReadModel(
                e.Id,
                e.ExpenseNumber,
                e.ExpenseDate,
                e.Description,
                e.LegalEntityId,
                e.CategoryId,
                e.BranchId,
                e.DepartmentId,
                e.PayeeName,
                e.CurrencyCode,
                e.SubtotalAmount,
                e.TaxAmount,
                e.TotalAmount,
                e.Status,
                e.PaymentMode,
                e.PaymentStatus,
                e.JournalEntryId,
                e.JournalEntryNumber
            ))
            .ToListAsync(ct);
    }
}
