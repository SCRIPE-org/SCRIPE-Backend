namespace CRM.Application.DTOs.Reports;

/// <summary>
/// Stage-level commercial metrics within a single currency bucket (SCRIPE-745).
/// </summary>
public sealed record StageReportItemDto(
    string StageKey,
    string LabelEn,
    string? LabelAr,
    int SortOrder,
    decimal? WinProbabilityPercent,
    bool RequiresVerifiedContact,
    int DealCount,
    decimal TotalAmount,
    decimal WeightedAmount,
    string CurrencyCode
);
