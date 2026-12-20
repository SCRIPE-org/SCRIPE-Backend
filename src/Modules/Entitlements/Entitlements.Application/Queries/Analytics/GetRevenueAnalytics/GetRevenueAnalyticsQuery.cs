using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetRevenueAnalytics;

namespace Entitlements.Application.Queries.Analytics.GetRevenueAnalytics;

/// <summary>
/// Get analytics overview KPIs for a date range.
/// TenantId = null → platform-wide analytics.
/// </summary>
public sealed record GetRevenueAnalyticsQuery(DateTime? From, DateTime? To, Guid? TenantId)
    : IQuery<Result<AnalyticsOverviewResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "revenue_analytics.view";
}
