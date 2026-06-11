using Entitlements.Application.Queries.Analytics.GetRevenueForecast;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GetRevenueForecast;

/// <summary>
/// Get revenue forecast (linear regression projection).
/// </summary>
public sealed record GetRevenueForecastQuery(
    int ForecastMonths,   // 3, 6, or 12
    Guid? TenantId
) : IQuery<Result<RevenueForecastResponse>>;
