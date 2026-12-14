using Core.Domain.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Expenses;

namespace Finance.Domain.Interfaces;

/// <summary>Summary aggregation projection for Expenses overview and reporting.</summary>
public sealed record ExpenseReportRowReadModel(
    Guid ExpenseId,
    string ExpenseNumber,
    DateOnly ExpenseDate,
    string Description,
    Guid LegalEntityId,
    Guid CategoryId,
    Guid? BranchId,
    Guid? DepartmentId,
    string? PayeeName,
    string CurrencyCode,
    decimal SubtotalAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    ExpenseStatus Status,
    ExpensePaymentMode PaymentMode,
    ExpensePaymentStatus PaymentStatus,
    Guid? JournalEntryId,
    string? JournalEntryNumber
);

/// <summary>Repository contract for company operating expenses, lines, attachments, and history.</summary>
public interface IExpenseRepository : IRepository<Expense, Guid>
{
    Task<bool> ExistsByNumberAsync(
        Guid tenantId,
        Guid legalEntityId,
        string expenseNumber,
        Guid? excludeId,
        CancellationToken ct = default
    );

    Task<string> GenerateNextNumberAsync(
        Guid tenantId,
        Guid legalEntityId,
        int year,
        CancellationToken ct = default
    );

    Task<FinanceScopeCandidates> GetDistinctScopeCandidatesAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<Expense> Items, int TotalCount)> GetPagedAsync(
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
    );

    Task<IReadOnlyList<ExpenseReportRowReadModel>> GetReportRowsAsync(
        Guid tenantId,
        Guid? legalEntityId,
        Guid? categoryId,
        Guid? branchId,
        Guid? departmentId,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<ExpenseLine>> GetLinesAsync(
        Guid tenantId,
        Guid expenseId,
        CancellationToken ct = default
    );

    Task ReplaceLinesAsync(
        Guid tenantId,
        Guid expenseId,
        IReadOnlyList<ExpenseLine> lines,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<ExpenseAttachment>> GetAttachmentsAsync(
        Guid tenantId,
        Guid expenseId,
        CancellationToken ct = default
    );

    Task<ExpenseAttachment?> GetAttachmentByIdAsync(
        Guid tenantId,
        Guid expenseId,
        Guid attachmentId,
        CancellationToken ct = default
    );

    Task AddAttachmentAsync(ExpenseAttachment attachment, CancellationToken ct = default);
    void RemoveAttachment(ExpenseAttachment attachment);

    Task<IReadOnlyList<ExpenseHistory>> GetHistoryAsync(
        Guid tenantId,
        Guid expenseId,
        CancellationToken ct = default
    );

    Task AddHistoryAsync(ExpenseHistory history, CancellationToken ct = default);
}
