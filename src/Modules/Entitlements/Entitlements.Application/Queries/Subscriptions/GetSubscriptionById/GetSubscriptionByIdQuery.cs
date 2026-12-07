using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;

/// <summary>Get a specific subscription by ID.</summary>
/// <summary>
/// Represents the GetSubscriptionByIdQuery type.
/// </summary>
public sealed record GetSubscriptionByIdQuery(string Id) : IQuery<Result<SubscriptionResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
