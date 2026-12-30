using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Contacts.Application.DTOs;

namespace Contacts.Application.Queries;

/// <summary>
/// Get contactMergeCandidates with pagination
/// </summary>
public sealed record GetMergeCandidatesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    Guid? ContactId = null
) : IQuery<Result<PagedResult<MergeCandidateListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Get contactMergeCandidate by ID — cached for 10 minutes
/// </summary>
public sealed record GetMergeCandidateByIdQuery(Guid Id)
    : IQuery<Result<MergeCandidateResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"ContactMergeCandidates:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
