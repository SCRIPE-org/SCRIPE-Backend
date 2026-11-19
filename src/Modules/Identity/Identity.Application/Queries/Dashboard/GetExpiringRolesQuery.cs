using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Get admin roles expiring within N days.
/// </summary>
public sealed record GetExpiringRolesQuery(int WithinDays = 7)
    : IQuery<Result<IReadOnlyList<ExpiringRoleAlert>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.Dashboard.Enabled";
}
