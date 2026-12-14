namespace Finance.Application.DTOs;

/// <summary>Expense overview KPIs and category/period analytics payload.</summary>
public sealed record ExpenseReportBucketDto(
    string Key,
    string LabelEn,
    string LabelAr,
    int Count,
    decimal TotalAmount,
    decimal PostedAmount,
    decimal PaidAmount,
    decimal OutstandingAmount
);

/// <summary>Monthly expense trend bucket for Expense reports and Overview.</summary>
public sealed record ExpenseMonthlyTrendDto(
    string MonthKey,
    int Count,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal OutstandingAmount
);

/// <summary>Overview and multi-dimensional expense reports synchronized with General Ledger postings.</summary>
public sealed record ExpenseReportsResponse(
    string CurrencyCode,
    int TotalCount,
    int ApprovedCount,
    int PendingApprovalCount,
    int PostedCount,
    int PaidCount,
    int OutstandingCount,
    decimal TotalAmount,
    decimal ApprovedAmount,
    decimal PendingApprovalAmount,
    decimal PostedAmount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    IReadOnlyList<ExpenseReportBucketDto> ByCategory,
    IReadOnlyList<ExpenseReportBucketDto> ByBranch,
    IReadOnlyList<ExpenseReportBucketDto> ByDepartment,
    IReadOnlyList<ExpenseReportBucketDto> ByLegalEntity,
    IReadOnlyList<ExpenseMonthlyTrendDto> Monthly
);
