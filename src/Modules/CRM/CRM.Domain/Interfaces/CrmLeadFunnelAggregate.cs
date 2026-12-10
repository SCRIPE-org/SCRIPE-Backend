namespace CRM.Domain.Interfaces;

/// <summary>
/// SQL-pushed lead conversion funnel counts grouped by lead status.
/// </summary>
public sealed record CrmLeadFunnelAggregate(
    int TotalLeads,
    int NewCount,
    int WorkingCount,
    int QualifiedCount,
    int ConvertedCount,
    int DisqualifiedCount
);
