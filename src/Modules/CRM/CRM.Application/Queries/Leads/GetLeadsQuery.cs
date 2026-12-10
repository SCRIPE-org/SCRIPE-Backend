using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Enums;

namespace CRM.Application.Queries.Leads;

/// <summary>
/// Query to retrieve a paged list of CRM leads filtered by D4 visibility, status, and search query.
/// </summary>
public sealed record GetLeadsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    LeadStatus? Status = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null,
    string? SortBy = null,
    string? SortDirection = null,
    string? Scope = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
) : IQuery<Result<PagedResult<CrmLeadDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
