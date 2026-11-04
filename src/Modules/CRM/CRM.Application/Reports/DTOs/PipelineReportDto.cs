namespace CRM.Application.Reports.DTOs;

/// <summary>
/// Stage-level commercial metrics within a single currency bucket (SCRIPE-745).
/// </summary>
public sealed record StageReportItemDto(
    string StageKey,
    string LabelEn,
    string? LabelAr,
    int SortOrder,
    decimal? WinProbabilityPercent,
    bool RequiresVerifiedParty,
    int DealCount,
    decimal TotalAmount,
    decimal WeightedAmount,
    string CurrencyCode
);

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

/// <summary>
/// Scoped lead qualification and conversion funnel summary.
/// </summary>
public sealed record LeadConversionFunnelDto(
    int TotalLeads,
    int NewCount,
    int WorkingCount,
    int QualifiedCount,
    int ConvertedCount,
    int DisqualifiedCount,
    decimal QualificationRatePercent,
    decimal ConversionRatePercent
);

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

/// <summary>
/// Scoped commercial activity and follow-up execution summary.
/// </summary>
public sealed record ActivitySummaryDto(
    int TotalActivitiesCount,
    int NotesCount,
    int CallsCount,
    int MeetingsCount,
    int CommunicationsSentCount,
    int FollowUpsScheduledCount
);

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
