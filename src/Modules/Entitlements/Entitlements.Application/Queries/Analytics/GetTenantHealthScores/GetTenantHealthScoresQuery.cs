using Entitlements.Application.Queries.Analytics.GetTenantHealthScores;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GetTenantHealthScores;

/// <summary>
/// Get tenant health scores (paginated).
/// </summary>
public sealed record GetTenantHealthScoresQuery(
    int Page,
    int PageSize,
    string? SortBy,
    bool SortDesc,
    decimal? MinHealthScore,
    decimal? MaxHealthScore
) : IQuery<Result<TenantHealthScoresPagedResponse>>;
