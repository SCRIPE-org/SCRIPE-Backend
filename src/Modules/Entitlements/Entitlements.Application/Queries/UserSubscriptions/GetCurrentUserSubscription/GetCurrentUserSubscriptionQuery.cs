using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.UserSubscriptions.GetCurrentUserSubscription;

namespace Entitlements.Application.Queries.UserSubscriptions.GetCurrentUserSubscription;

/// <summary>
/// Get the caller's own active subscription within the current tenant context.
/// Used by end-users to check their own access tier.
/// </summary>
public sealed record GetCurrentUserSubscriptionQuery(string TenantId)
    : IQuery<Result<UserSubscriptionResponse?>>;
