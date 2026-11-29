namespace CRM.Application.DTOs.Reports;

/// <summary>
/// Scoped deal win/loss velocity and closure analytics.
/// </summary>
public sealed record WinLossSummaryDto(
    int TotalClosedCount,
    int WonCount,
    int LostCount,
    decimal WinRatePercent,
    decimal AverageDealCycleDays
);
