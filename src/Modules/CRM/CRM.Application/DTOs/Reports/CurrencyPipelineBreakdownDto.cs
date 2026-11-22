namespace CRM.Application.DTOs.Reports;

/// <summary>
/// Currency-isolated commercial pipeline breakdown (prevents cross-currency addition).
/// </summary>
public sealed record CurrencyPipelineBreakdownDto(
    string CurrencyCode,
    decimal TotalOpenAmount,
    decimal TotalWeightedAmount,
    decimal TotalWonAmount,
    decimal TotalLostAmount,
    int OpenDealsCount,
    int WonDealsCount,
    int LostDealsCount,
    IReadOnlyList<StageReportItemDto> Stages
);
