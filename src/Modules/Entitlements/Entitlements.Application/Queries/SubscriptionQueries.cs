using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>Get all subscriptions for a tenant (including history).</summary>
public sealed record GetTenantSubscriptionsQuery(string TenantId)
    : IQuery<List<SubscriptionListResponse>>;

/// <summary>Get a specific subscription by ID.</summary>
public sealed record GetSubscriptionByIdQuery(string Id) : IQuery<SubscriptionResponse>;
