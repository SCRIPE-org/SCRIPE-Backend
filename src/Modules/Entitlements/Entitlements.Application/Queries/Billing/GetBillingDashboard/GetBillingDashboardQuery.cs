using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetBillingDashboard;

namespace Entitlements.Application.Queries.Billing.GetBillingDashboard;

/// <summary>
/// Get billing dashboard KPIs — all computation is done server-side.
/// Optional currency filter to view dashboard in a specific currency.
/// </summary>
public sealed record GetBillingDashboardQuery(string? Currency)
    : IQuery<Result<BillingDashboardResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "billing.manage";
}
