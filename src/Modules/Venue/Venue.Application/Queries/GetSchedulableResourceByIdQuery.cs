using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Gets a schedulable resource by encrypted identifier — cached for 10 minutes.</summary>
public sealed record GetSchedulableResourceByIdQuery(string Id)
    : IQuery<Result<SchedulableResourceResponse>>,
        ICacheable,
        IRequireFeature
{
    /// <inheritdoc />
    public string CacheKey => $"SchedulableResources:{Id}";

    /// <inheritdoc />
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
