namespace CRM.Application.DTOs.Reports;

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
