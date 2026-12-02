using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.EditionCategories.GetEditionCategoryById;

namespace Entitlements.Application.Queries.EditionCategories.GetEditionCategoryById;

/// <summary>
/// Query to get detailed information about a single edition category.
/// </summary>
public sealed record GetEditionCategoryByIdQuery(string Id)
    : IQuery<Result<EditionCategoryResponse>>,
        ICacheable
{
    public string CacheKey => $"EditionCategories:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
