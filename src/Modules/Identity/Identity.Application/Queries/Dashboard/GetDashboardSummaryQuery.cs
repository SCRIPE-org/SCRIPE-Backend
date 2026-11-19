using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Get dashboard KPI summary counts.
/// </summary>
public sealed record GetDashboardSummaryQuery()
    : IQuery<Result<DashboardSummaryResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.Dashboard.Enabled";
}
