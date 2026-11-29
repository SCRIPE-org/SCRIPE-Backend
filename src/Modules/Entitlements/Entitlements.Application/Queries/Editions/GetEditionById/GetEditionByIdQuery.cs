using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Editions.GetEditionById;

namespace Entitlements.Application.Queries.Editions.GetEditionById;

/// <summary>Get edition details with feature values.</summary>
/// <summary>
/// Represents the GetEditionByIdQuery type.
/// </summary>
public sealed record GetEditionByIdQuery(string Id) : IQuery<Result<EditionResponse>>, ICacheable
{
    public string CacheKey => $"Editions:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
