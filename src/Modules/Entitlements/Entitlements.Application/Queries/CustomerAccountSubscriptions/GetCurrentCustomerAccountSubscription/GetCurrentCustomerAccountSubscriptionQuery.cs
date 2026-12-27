using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCurrentCustomerAccountSubscription;

namespace Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCurrentCustomerAccountSubscription;

/// <summary>
/// Get the caller's own active subscription within the current tenant context.
/// Used by end-users to check their own access tier.
/// </summary>
public sealed record GetCurrentCustomerAccountSubscriptionQuery(string TenantId)
    : IQuery<Result<CustomerAccountSubscriptionResponse?>>;
