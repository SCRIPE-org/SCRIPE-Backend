using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;

/// <summary>
/// Query to retrieve a downgrade impact report before changing editions.
/// Returns which resources would overflow if the tenant switches to the target edition.
/// </summary>
public sealed record GetDowngradeImpactQuery(string TenantId, string TargetEditionId)
    : IQuery<Result<DowngradeImpactReport>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "editions.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
