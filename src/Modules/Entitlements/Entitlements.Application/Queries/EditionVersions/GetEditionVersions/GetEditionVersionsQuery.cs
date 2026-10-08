using Entitlements.Application.Queries.EditionVersions.GetEditionVersions;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.EditionVersions.GetEditionVersions;

/// <summary>Get all versions for an edition.</summary>
/// <summary>
/// Represents the GetEditionVersionsQuery type.
/// </summary>
public sealed record GetEditionVersionsQuery(string EditionId)
    : IQuery<Result<List<EditionVersionListResponse>>>,
        ICacheable
{
    public string CacheKey => $"EditionVersions:{EditionId}";
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(5);
}
