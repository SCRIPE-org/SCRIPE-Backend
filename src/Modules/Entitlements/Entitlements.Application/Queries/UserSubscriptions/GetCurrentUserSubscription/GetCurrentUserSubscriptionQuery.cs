using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.UserSubscriptions.GetMyUserSubscription;

namespace Entitlements.Application.Queries.UserSubscriptions.GetMyUserSubscription;

/// <summary>
/// Get the caller's own active subscription within the current tenant context.
/// Used by end-users to check their own access tier.
/// </summary>
public sealed record GetMyUserSubscriptionQuery(string TenantId)
    : IQuery<Result<UserSubscriptionResponse?>>;
