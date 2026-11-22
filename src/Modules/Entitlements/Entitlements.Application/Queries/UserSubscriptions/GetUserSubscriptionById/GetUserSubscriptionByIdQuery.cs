using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.UserSubscriptions.GetUserSubscriptionById;

namespace Entitlements.Application.Queries.UserSubscriptions.GetUserSubscriptionById;

/// <summary>Get a specific user subscription by ID.</summary>
/// <summary>
/// Represents the GetUserSubscriptionByIdQuery type.
/// </summary>
public sealed record GetUserSubscriptionByIdQuery(string Id, string TenantId)
    : IQuery<Result<UserSubscriptionResponse>>;
