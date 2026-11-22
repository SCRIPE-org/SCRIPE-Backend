using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Opportunities;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Composite detail DTO containing an opportunity projection and its ordered stage transition history.
/// </summary>
public sealed record OpportunityDetailDto(
    CrmOpportunityDto Opportunity,
    IReadOnlyList<CrmOpportunityStageHistoryDto> StageHistory
);
