using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Get IPs with most failed login attempts.
/// </summary>
public sealed record GetTopBlockedIPsQuery(int Days = 30, int Limit = 10)
    : IQuery<Result<IReadOnlyList<BlockedIPSummary>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.SecurityPage.Enabled";
}
