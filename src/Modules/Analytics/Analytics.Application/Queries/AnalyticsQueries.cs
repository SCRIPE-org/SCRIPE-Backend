using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Analytics.Application.DTOs;

namespace Analytics.Application.Queries;

/// <summary>
/// Operator-facing view of the append-only event stream, most recent first,
/// optionally filtered by event name.
/// </summary>
public sealed record GetAnalyticsEventsQuery(
    int Page = 1,
    int PageSize = 20,
    string? EventName = null
) : IQuery<Result<PagedResult<AnalyticsEventResponse>>>;

/// <summary>
/// Daily operational-projection buckets for one event name over an inclusive UTC
/// date range.
/// </summary>
public sealed record GetDailyMetricsQuery(
    string EventName,
    DateTime FromDateUtc,
    DateTime ToDateUtc
) : IQuery<Result<IReadOnlyList<AnalyticsDailyMetricResponse>>>;
