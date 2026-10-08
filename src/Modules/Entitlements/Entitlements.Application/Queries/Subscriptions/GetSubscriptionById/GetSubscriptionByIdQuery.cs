using Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;

/// <summary>Get a specific subscription by ID.</summary>
/// <summary>
/// Represents the GetSubscriptionByIdQuery type.
/// </summary>
public sealed record GetSubscriptionByIdQuery(string Id) : IQuery<Result<SubscriptionResponse>>;
