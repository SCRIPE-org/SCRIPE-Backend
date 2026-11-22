namespace CRM.Application.DTOs.Reports;

/// <summary>
/// D4-scoped commercial pipeline and sales performance report response (EP-REPORTS-PIPELINE / SCRIPE-745).
/// </summary>
public sealed record PipelineReportDto(
    string PipelineNameEn,
    string? PipelineNameAr,
    bool IsAmountMasked,
    IReadOnlyList<CurrencyPipelineBreakdownDto> CurrencyBreakdowns,
    LeadConversionFunnelDto LeadFunnel,
    WinLossSummaryDto WinLoss,
    ActivitySummaryDto Activities,
    DateTime GeneratedAtUtc
);
