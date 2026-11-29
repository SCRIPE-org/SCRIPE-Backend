using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;

namespace Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;

/// <summary>Get a specific subscription by ID.</summary>
/// <summary>
/// Represents the GetSubscriptionByIdQuery type.
/// </summary>
public sealed record GetSubscriptionByIdQuery(string Id) : IQuery<Result<SubscriptionResponse>>;
