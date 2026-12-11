using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dashboard;

/// <summary>
/// Query criteria record used to fetch records for get compliance dashboard query.
/// Contains fields such as TenantId.
/// </summary>
public sealed record GetComplianceDashboardQuery(Guid? TenantId)
    : IQuery<Result<ComplianceDashboardResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
