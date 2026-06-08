using Core.Application.Caching;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>
/// Query to get a paginated list of edition categories.
/// </summary>
public sealed record GetEditionCategoriesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<EditionCategoryListResponse>>>;

/// <summary>
/// Query to get detailed information about a single edition category.
/// </summary>
public sealed record GetEditionCategoryByIdQuery(string Id) : IQuery<Result<EditionCategoryResponse>>, ICacheable
{
    public string CacheKey => $"EditionCategories:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
