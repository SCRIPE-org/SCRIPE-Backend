using Entitlements.Application.Queries.UserSubscriptions.GetUserSubscriptionById;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.UserSubscriptions.GetUserSubscriptionById;

/// <summary>Get a specific user subscription by ID.</summary>
/// <summary>
/// Represents the GetUserSubscriptionByIdQuery type.
/// </summary>
public sealed record GetUserSubscriptionByIdQuery(string Id, string TenantId)
    : IQuery<Result<UserSubscriptionResponse>>;
