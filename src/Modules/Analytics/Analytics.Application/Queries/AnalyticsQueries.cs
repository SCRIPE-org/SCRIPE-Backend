using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Analytics.Application.DTOs;

namespace Analytics.Application.Queries;

/// <summary>
/// Operator-facing view of the append-only event stream, most recent first,
/// optionally filtered by event name.
/// </summary>
/// <remarks>
/// Gated by <c>Analytics.Enabled</c> (<see cref="IRequireFeature"/>): the module's
/// feature flags were previously enforced only as UI-nav visibility
/// (<c>AnalyticsMenuProvider</c>'s <c>Analytics.Access</c> gate), never in the request
/// pipeline itself â€” a disabled tenant's admin holding the raw
/// <c>analytics-events.view</c> permission could still call this query directly. This
/// closes that gap the same way every other feature-gated query/command in the
/// codebase does, via <c>FeatureCheckBehavior</c>.
/// </remarks>
/// <summary>
/// Represents the GetAnalyticsEventsQuery type.
/// </summary>
public sealed record GetAnalyticsEventsQuery(
    int Page = 1,
    int PageSize = 20,
    string? EventName = null
) : IQuery<Result<PagedResult<AnalyticsEventResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Analytics.Enabled";
}

/// <summary>
/// Daily operational-projection buckets for one event name over an inclusive UTC
/// date range.
/// </summary>
/// <remarks>Gated by <c>Analytics.Enabled</c> â€” see <see cref="GetAnalyticsEventsQuery"/>.</remarks>
/// <summary>
/// Represents the GetDailyMetricsQuery type.
/// </summary>
public sealed record GetDailyMetricsQuery(
    string EventName,
    DateTime FromDateUtc,
    DateTime ToDateUtc
) : IQuery<Result<IReadOnlyList<AnalyticsDailyMetricResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Analytics.Enabled";
}
