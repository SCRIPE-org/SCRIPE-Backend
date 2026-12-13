namespace Finance.Application.DTOs;

/// <summary>Request payload to create a fiscal accounting period.</summary>
public sealed record CreateAccountingPeriodRequest(
    string LegalEntityId,
    string Code,
    string NameEn,
    string NameAr,
    int FiscalYear,
    int PeriodNumber,
    DateOnly StartDate,
    DateOnly EndDate
);
