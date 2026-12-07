using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Queries.Connect.GetConnectAccount;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Connect.GetConnectAccount;

/// <summary>Get a tenant's Stripe Connect account status.</summary>
/// <summary>
/// Represents the GetConnectAccountQuery type.
/// </summary>
public sealed record GetConnectAccountQuery(string TenantId)
    : IQuery<Result<ConnectAccountResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "stripe_connect.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
