using Entitlements.Application.Queries.EditionCategories.GetEditionCategoryById;
using Core.Application.Caching;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.EditionCategories.GetEditionCategoryById;

/// <summary>
/// Query to get detailed information about a single edition category.
/// </summary>
public sealed record GetEditionCategoryByIdQuery(string Id) : IQuery<Result<EditionCategoryResponse>>, ICacheable
{
    public string CacheKey => $"EditionCategories:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
