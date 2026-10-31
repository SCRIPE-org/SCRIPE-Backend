using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Leads.DTOs;
using CRM.Domain.Enums;

namespace CRM.Application.Leads.Queries;

/// <summary>
/// Query to retrieve a paged list of CRM leads filtered by D4 visibility, status, and search query.
/// </summary>
public sealed record GetLeadsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    LeadStatus? Status = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IRequest<Result<PagedResult<CrmLeadDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
