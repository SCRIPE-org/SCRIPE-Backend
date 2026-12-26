using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;

namespace Contacts.Application.Queries;

/// <summary>
/// Get contactRelationships with pagination
/// </summary>
public sealed record GetContactRelationshipsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    Guid? ContactId = null
) : IQuery<Result<PagedResult<ContactRelationshipListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Get contactRelationship by ID — cached for 10 minutes
/// </summary>
public sealed record GetContactRelationshipByIdQuery(Guid Id)
    : IQuery<Result<ContactRelationshipResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"ContactRelationships:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
