using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Get login activity chart data (success/failed per day).
/// </summary>
public sealed record GetLoginActivityQuery(int Days = 30)
    : IQuery<Result<IReadOnlyList<LoginActivityPoint>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.Dashboard.Enabled";
}
