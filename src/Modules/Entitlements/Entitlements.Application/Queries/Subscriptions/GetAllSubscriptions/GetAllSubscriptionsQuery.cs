using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;

namespace Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;

/// <summary>Get all active subscriptions across all tenants (for subscriptions overview).</summary>
/// <summary>
/// Represents the GetAllSubscriptionsQuery type.
/// </summary>
public sealed record GetAllSubscriptionsQuery(string? SortBy = null, string? SortDirection = null)
    : IQuery<Result<List<GlobalSubscriptionItem>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.view";
}
