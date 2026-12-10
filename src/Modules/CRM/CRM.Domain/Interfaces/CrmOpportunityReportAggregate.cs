namespace CRM.Domain.Interfaces;

/// <summary>
/// SQL-pushed opportunity report aggregates eliminating in-memory row caps.
/// </summary>
public sealed record CrmOpportunityReportAggregate(
    IReadOnlyList<CrmOpportunityStageAggregate> StageBuckets,
    int TotalClosedCount,
    int WonCount,
    int LostCount,
    decimal AverageDealCycleDays
);
