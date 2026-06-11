using Entitlements.Application.Queries.EditionCategories.GetEditionCategories;
using Core.Application.Caching;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.EditionCategories.GetEditionCategories;

/// <summary>
/// Query to get a paginated list of edition categories.
/// </summary>
public sealed record GetEditionCategoriesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<EditionCategoryListResponse>>>;
