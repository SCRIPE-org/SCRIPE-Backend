using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetCurrentTenantSubscription;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetCurrentTenantSubscription;

/// <summary>
/// Self-service query: Get the active subscription for the current user's tenant.
/// Used by tenant users on the "Current Subscription" page — returns the Tier 1
/// TenantSubscription (edition-level), not Tier 2 CustomerAccountSubscription.
/// </summary>
public sealed record GetCurrentTenantSubscriptionQuery : IQuery<Result<SubscriptionResponse?>>;
