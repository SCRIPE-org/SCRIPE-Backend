using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Queries.Commissions.GetTenantPayouts;
using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Commissions.GetTenantPayouts;

/// <summary>Get payout history for a specific tenant.</summary>
/// <summary>
/// Represents the GetTenantPayoutsQuery type.
/// </summary>
public sealed record GetTenantPayoutsQuery(string TenantId, int Page = 1, int PageSize = 20)
    : IQuery<Result<PayoutHistoryResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "stripe_connect.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
