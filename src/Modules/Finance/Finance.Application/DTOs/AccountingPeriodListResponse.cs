namespace Finance.Application.DTOs;

/// <summary>Summary view of a legal-entity scoped accounting period.</summary>
public sealed record AccountingPeriodListResponse(
    string Id,
    string LegalEntityId,
    string Code,
    string NameEn,
    string NameAr,
    int FiscalYear,
    int PeriodNumber,
    DateOnly StartDate,
    DateOnly EndDate,
    int Status,
    long RowVersion
);
