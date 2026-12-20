using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries.Commissions.GetCommissionDashboard;
using Entitlements.Application.Queries.Connect;

namespace Entitlements.Application.Queries.Commissions.GetCommissionDashboard;

/// <summary>Get platform-wide commission dashboard stats.</summary>
/// <summary>
/// Represents the GetCommissionDashboardQuery type.
/// </summary>
public sealed record GetCommissionDashboardQuery()
    : IQuery<Result<CommissionDashboardResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "commissions.view";
}
