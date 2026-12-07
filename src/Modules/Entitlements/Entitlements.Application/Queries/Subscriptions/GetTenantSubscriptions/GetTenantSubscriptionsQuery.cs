using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetTenantSubscriptions;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Subscriptions.GetTenantSubscriptions;

/// <summary>Get all subscriptions for a tenant (including history).</summary>
/// <summary>
/// Represents the GetTenantSubscriptionsQuery type.
/// </summary>
public sealed record GetTenantSubscriptionsQuery(
    string TenantId,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<List<SubscriptionListResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
