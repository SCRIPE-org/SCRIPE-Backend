namespace Finance.Application.DTOs;

/// <summary>Detailed view of a legal-entity scoped accounting period.</summary>
public sealed record AccountingPeriodResponse(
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
    DateTime? ClosedAt,
    string? ClosedBy,
    DateTime? LockedAt,
    string? LockedBy,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    long RowVersion
);
