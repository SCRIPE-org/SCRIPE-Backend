using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries.Connect.GetConnectDashboardLink;

namespace Entitlements.Application.Queries.Connect.GetConnectDashboardLink;

/// <summary>Get the Stripe Express dashboard URL for a tenant.</summary>
/// <summary>
/// Represents the GetConnectDashboardLinkQuery type.
/// </summary>
public sealed record GetConnectDashboardLinkQuery(string TenantId)
    : IQuery<Result<string>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "stripe_connect.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
