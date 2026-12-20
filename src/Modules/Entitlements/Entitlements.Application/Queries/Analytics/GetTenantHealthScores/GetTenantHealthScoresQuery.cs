using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetTenantHealthScores;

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
) : IQuery<Result<TenantHealthScoresPagedResponse>>, IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission =>
        "revenue_analytics.view_health";
}
