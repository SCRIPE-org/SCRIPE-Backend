using Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;

/// <summary>Get all active subscriptions across all tenants (for subscriptions overview).</summary>
/// <summary>
/// Represents the GetAllSubscriptionsQuery type.
/// </summary>
public sealed record GetAllSubscriptionsQuery() : IQuery<Result<List<GlobalSubscriptionItem>>>;
