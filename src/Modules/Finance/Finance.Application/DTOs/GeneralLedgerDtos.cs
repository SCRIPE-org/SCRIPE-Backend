namespace Finance.Application.DTOs;

/// <summary>Single posted movement line projected into an account's general ledger.</summary>
public sealed record GeneralLedgerMovementDto(
    string JournalEntryId,
    string JournalLineId,
    string AccountingPeriodId,
    string PeriodCode,
    string EntryNumber,
    DateOnly EntryDate,
    DateTime? PostedAt,
    string Description,
    string? LineDescription,
    string CurrencyCode,
    string? Reference,
    string? SourceModule,
    string? SourceReference,
    int EntryStatus,
    int LineNumber,
    string? BranchId,
    string? DepartmentId,
    decimal DebitAmount,
    decimal CreditAmount,
    decimal RunningBalance
);

/// <summary>Account general ledger response with opening, movement, and closing balances.</summary>
public sealed record GeneralLedgerResponse(
    string LegalEntityId,
    string AccountingAccountId,
    string AccountCode,
    string AccountNameEn,
    string AccountNameAr,
    int AccountType,
    int NormalBalance,
    DateOnly? EffectiveFromDate,
    DateOnly? EffectiveToDate,
    string CurrencyCode,
    decimal OpeningDebitTotal,
    decimal OpeningCreditTotal,
    decimal OpeningBalance,
    decimal PeriodDebitTotal,
    decimal PeriodCreditTotal,
    decimal ClosingBalance,
    int TotalCount,
    int PageNumber,
    int PageSize,
    IReadOnlyList<GeneralLedgerMovementDto> Items
);
