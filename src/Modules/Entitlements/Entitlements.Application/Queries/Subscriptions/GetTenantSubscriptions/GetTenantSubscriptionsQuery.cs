using Entitlements.Application.Queries.Subscriptions.GetTenantSubscriptions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Subscriptions.GetTenantSubscriptions;

/// <summary>Get all subscriptions for a tenant (including history).</summary>
/// <summary>
/// Represents the GetTenantSubscriptionsQuery type.
/// </summary>
public sealed record GetTenantSubscriptionsQuery(string TenantId)
    : IQuery<Result<List<SubscriptionListResponse>>>;
