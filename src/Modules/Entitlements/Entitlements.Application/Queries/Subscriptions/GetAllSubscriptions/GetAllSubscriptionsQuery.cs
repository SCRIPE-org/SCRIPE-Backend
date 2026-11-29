using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;

namespace Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;

/// <summary>Get all active subscriptions across all tenants (for subscriptions overview).</summary>
/// <summary>
/// Represents the GetAllSubscriptionsQuery type.
/// </summary>
public sealed record GetAllSubscriptionsQuery() : IQuery<Result<List<GlobalSubscriptionItem>>>;
