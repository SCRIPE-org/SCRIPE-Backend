using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Get admin's favorited themes (paginated).
/// Requires: any authenticated admin.
/// </summary>
public sealed record GetFavoriteThemesQuery(int Page = 1, int PageSize = 12)
    : IQuery<Result<PagedResult<ThemeCardDto>>>;
