using Entitlements.Application.Queries.Subscriptions.GetMyTenantSubscription;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetMyTenantSubscription;

/// <summary>
/// Self-service query: Get the active subscription for the current user's tenant.
/// Used by tenant admins on the "My Subscription" page — returns the Tier 1
/// TenantSubscription (edition-level), not Tier 2 UserSubscription.
/// </summary>
public sealed record GetMyTenantSubscriptionQuery
    : IQuery<Result<SubscriptionResponse?>>;
