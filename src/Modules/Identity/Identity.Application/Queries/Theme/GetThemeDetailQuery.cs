using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Get full theme detail by slug (for preview modal).
/// Includes ThemeDataJson for live preview rendering.
/// Requires: any authenticated admin.
/// </summary>
public sealed record GetThemeDetailQuery(string Slug) : IQuery<Result<ThemeDetailDto>>;
