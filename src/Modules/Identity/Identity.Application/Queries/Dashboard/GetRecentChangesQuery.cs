using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Get recent entity changes for the activity feed.
/// </summary>
public sealed record GetRecentChangesQuery(int Limit = 10)
    : IQuery<Result<IReadOnlyList<AuditLogListResponse>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.Dashboard.Enabled";
}
