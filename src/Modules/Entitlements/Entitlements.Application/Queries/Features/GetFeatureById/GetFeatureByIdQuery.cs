using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Features.GetFeatureById;

namespace Entitlements.Application.Queries.Features.GetFeatureById;

/// <summary>
/// Get feature by ID — cached for 10 minutes
/// </summary>
public sealed record GetFeatureByIdQuery(string Id) : IQuery<Result<FeatureResponse>>, ICacheable
{
    public string CacheKey => $"Features:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
