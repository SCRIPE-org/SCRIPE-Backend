using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Media.Application.DTOs;

namespace Media.Application.Queries;

/// <summary>
/// Get medias with pagination
/// </summary>
public sealed record GetMediasQuery(int Page = 1, int PageSize = 20, string? Search = null)
    : IQuery<Result<PagedResult<MediasListResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Get medias by ID — cached for 10 minutes
/// </summary>
public sealed record GetMediasByIdQuery(string Id)
    : IQuery<Result<MediasResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"Medias:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Media.Enabled";
}
