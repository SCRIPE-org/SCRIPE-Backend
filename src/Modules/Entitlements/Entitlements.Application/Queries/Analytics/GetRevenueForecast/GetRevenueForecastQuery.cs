using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetRevenueForecast;

namespace Entitlements.Application.Queries.Analytics.GetRevenueForecast;

/// <summary>
/// Get revenue forecast (linear regression projection).
/// </summary>
public sealed record GetRevenueForecastQuery(
    int ForecastMonths, // 3, 6, or 12
    Guid? TenantId
) : IQuery<Result<RevenueForecastResponse>>, IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "revenue_analytics.view";
}
