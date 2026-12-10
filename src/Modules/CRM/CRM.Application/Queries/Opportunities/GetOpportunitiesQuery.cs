using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Enums;

namespace CRM.Application.Queries.Opportunities;

/// <summary>
/// Query for retrieving a paged list of CRM opportunities under D4/B visibility rules.
/// </summary>
public sealed record GetOpportunitiesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    OpportunityStatus? Status = null,
    string? StageKey = null,
    string? CurrencyCode = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null,
    string? SortBy = null,
    string? SortDirection = null,
    string? Scope = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? PipelineId = null
) : IQuery<Result<PagedResult<CrmOpportunityDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
