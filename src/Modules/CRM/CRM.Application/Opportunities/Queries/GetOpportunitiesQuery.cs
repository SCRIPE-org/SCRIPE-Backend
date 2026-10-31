using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Enums;

namespace CRM.Application.Opportunities.Queries;

/// <summary>
/// Query to retrieve a paged list of CRM Opportunities filtered by D4 visibility, status, stage, currency, and search.
/// </summary>
public sealed record GetOpportunitiesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    OpportunityStatus? Status = null,
    string? StageKey = null,
    string? CurrencyCode = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IRequest<Result<PagedResult<CrmOpportunityDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
