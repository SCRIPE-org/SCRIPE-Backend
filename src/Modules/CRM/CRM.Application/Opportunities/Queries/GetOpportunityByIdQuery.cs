using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Opportunities.DTOs;

namespace CRM.Application.Opportunities.Queries;

/// <summary>
/// Composite detail DTO containing an opportunity projection and its ordered stage transition history.
/// </summary>
public sealed record OpportunityDetailDto(
    CrmOpportunityDto Opportunity,
    IReadOnlyList<CrmOpportunityStageHistoryDto> StageHistory
);

/// <summary>
/// Query to retrieve a single Opportunity by encrypted ID including its audit stage history.
/// </summary>
public sealed record GetOpportunityByIdQuery(
    string Id,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IRequest<Result<OpportunityDetailDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
