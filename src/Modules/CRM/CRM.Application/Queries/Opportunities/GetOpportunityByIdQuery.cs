using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Opportunities;

namespace CRM.Application.Queries.Opportunities;

/// <summary>
/// Query to retrieve a single Opportunity by encrypted ID including its audit stage history.
/// </summary>
public sealed record GetOpportunityByIdQuery(
    string Id,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IQuery<Result<OpportunityDetailDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
