using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Contacts.DTOs;

namespace CRM.Application.Contacts.Queries;

/// <summary>
/// Query to retrieve a paged list of commercial contacts.
/// </summary>
public sealed record GetContactsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? AccountId = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IRequest<Result<PagedResult<CrmContactDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
