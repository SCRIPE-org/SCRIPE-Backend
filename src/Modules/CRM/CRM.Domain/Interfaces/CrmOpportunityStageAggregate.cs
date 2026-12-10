using CRM.Domain.Enums;

namespace CRM.Domain.Interfaces;

/// <summary>
/// SQL-aggregated deal metrics grouped by currency, status, and pipeline stage key.
/// </summary>
public sealed record CrmOpportunityStageAggregate(
    string CurrencyCode,
    OpportunityStatus Status,
    string StageKey,
    int DealCount,
    decimal TotalAmount
);
