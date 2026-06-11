using Entitlements.Application.Queries.Analytics.GetRevenueAnalytics;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GetRevenueAnalytics;

/// <summary>
/// Get analytics overview KPIs for a date range.
/// TenantId = null → platform-wide analytics.
/// </summary>
public sealed record GetRevenueAnalyticsQuery(
    DateTime? From,
    DateTime? To,
    Guid? TenantId
) : IQuery<Result<AnalyticsOverviewResponse>>;
