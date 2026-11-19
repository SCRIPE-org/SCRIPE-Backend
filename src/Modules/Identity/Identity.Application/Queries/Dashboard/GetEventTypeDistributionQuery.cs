using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Get event type distribution for pie charts.
/// </summary>
public sealed record GetEventTypeDistributionQuery(int Days = 30)
    : IQuery<Result<IReadOnlyList<EventTypeCount>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.Dashboard.Enabled";
}
