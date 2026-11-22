using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Get featured themes for the hero carousel.
/// Returns up to 6 curated themes, auto-filtering expired features.
/// Requires: any authenticated admin.
/// </summary>
public sealed record GetFeaturedThemesQuery(int Limit = 6)
    : IQuery<Result<IReadOnlyList<ThemeCardDto>>>;
