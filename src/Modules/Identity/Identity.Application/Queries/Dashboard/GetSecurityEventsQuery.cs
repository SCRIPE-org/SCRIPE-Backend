using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Get security events (failed logins, lockouts, access denied) summary.
/// </summary>
public sealed record GetSecurityEventsQuery(int Days = 7)
    : IQuery<Result<IReadOnlyList<SecurityEventSummary>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.SecurityPage.Enabled";
}
