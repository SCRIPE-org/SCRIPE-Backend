using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Get paginated marketplace themes with filtering and sorting.
/// All filtering, edition gating, and enrichment computed server-side.
/// Requires: any authenticated admin.
/// </summary>
public sealed record GetThemeMarketplaceQuery(
    int Page = 1,
    int PageSize = 12,
    string? Search = null,
    string? Category = null,
    string? TargetIndustry = null,
    string[]? Tags = null,
    bool? IsFree = null,
    bool? HasDarkMode = null,
    bool? HasAccessibility = null,
    bool? IsFeatured = null,
    string? CompatibleLayout = null,
    string SortBy = "popular"
) : IQuery<Result<PagedResult<ThemeCardDto>>>;
