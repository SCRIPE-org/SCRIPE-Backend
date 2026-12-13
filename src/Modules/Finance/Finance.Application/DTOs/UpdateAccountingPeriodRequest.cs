namespace Finance.Application.DTOs;

/// <summary>Request payload to update an open accounting period.</summary>
public sealed record UpdateAccountingPeriodRequest(
    string Code,
    string NameEn,
    string NameAr,
    int FiscalYear,
    int PeriodNumber,
    DateOnly StartDate,
    DateOnly EndDate,
    long RowVersion = 0
);
