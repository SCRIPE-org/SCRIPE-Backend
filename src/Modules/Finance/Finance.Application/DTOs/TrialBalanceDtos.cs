namespace Finance.Application.DTOs;

/// <summary>Single account row in a hierarchical or flat six-column trial balance schedule.</summary>
public sealed record TrialBalanceRowDto(
    string AccountingAccountId,
    string? ParentAccountId,
    int Level,
    string Code,
    string NameEn,
    string NameAr,
    int AccountType,
    int NormalBalance,
    bool IsPostable,
    bool IsActive,
    decimal OpeningDebit,
    decimal OpeningCredit,
    decimal PeriodDebit,
    decimal PeriodCredit,
    decimal ClosingDebit,
    decimal ClosingCredit
);

/// <summary>Balanced six-column trial balance report derived strictly from posted journal entries.</summary>
public sealed record TrialBalanceResponse(
    string LegalEntityId,
    int? FiscalYear,
    string? AccountingPeriodId,
    DateOnly? EffectiveFromDate,
    DateOnly? EffectiveToDate,
    string CurrencyCode,
    bool IncludeZeroBalances,
    bool IncludeHierarchy,
    decimal TotalOpeningDebit,
    decimal TotalOpeningCredit,
    decimal TotalPeriodDebit,
    decimal TotalPeriodCredit,
    decimal TotalClosingDebit,
    decimal TotalClosingCredit,
    bool IsBalanced,
    IReadOnlyList<TrialBalanceRowDto> Rows
);
