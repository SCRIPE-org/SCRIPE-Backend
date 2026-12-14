using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;
using Finance.Domain.Expenses;

namespace Finance.Application.Queries;

/// <summary>Paginated directory query for company operating expenses.</summary>
public sealed record GetExpensesQuery(
    string LegalEntityId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    ExpenseStatus? Status = null,
    ExpensePaymentStatus? PaymentStatus = null,
    string? CategoryId = null,
    string? BranchId = null,
    string? DepartmentId = null,
    DateOnly? DateFrom = null,
    DateOnly? DateTo = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<ExpenseListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Full detail query for an operating expense including lines, attachments, and history.</summary>
public sealed record GetExpenseByIdQuery(string Id)
    : IQuery<Result<ExpenseDetailResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Multi-dimensional financial expense overview and reporting query.</summary>
public sealed record GetExpenseReportsQuery(
    string? LegalEntityId = null,
    string? CategoryId = null,
    string? BranchId = null,
    string? DepartmentId = null,
    DateOnly? DateFrom = null,
    DateOnly? DateTo = null
) : IQuery<Result<ExpenseReportsResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}
