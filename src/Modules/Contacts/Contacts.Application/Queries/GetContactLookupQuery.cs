using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Contacts.Application.DTOs;
using Contacts.Domain.Enums;

namespace Contacts.Application.Queries;

/// <summary>Search typed Contact identities for an authorized contact selector.</summary>
public sealed record GetPartyContactLookupQuery(
    ContactType Type,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<PartyContactLookupResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
