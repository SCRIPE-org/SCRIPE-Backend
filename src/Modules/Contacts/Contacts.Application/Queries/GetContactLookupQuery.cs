using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Contacts.Application.Queries;

/// <summary>Search typed Contact identities for an authorized contact selector.</summary>
public sealed record GetContactLookupQuery(
    ContactType Type,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<ContactLookupResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
