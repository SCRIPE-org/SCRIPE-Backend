using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Contacts;

namespace CRM.Application.Queries.Contacts;

/// <summary>
/// Query to retrieve a paged list of commercial contacts.
/// </summary>
public sealed record GetContactsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? AccountId = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null,
    string? SortBy = null,
    string? SortDirection = null,
    string? Scope = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
) : IQuery<Result<PagedResult<CrmContactDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
