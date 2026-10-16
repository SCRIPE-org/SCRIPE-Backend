using Entitlements.Application.Queries.UserSubscriptions.GetUserSubscriptions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.UserSubscriptions.GetUserSubscriptions;

/// <summary>Get paginated list of user subscriptions for a tenant (admin view).</summary>
/// <summary>
/// Represents the GetUserSubscriptionsQuery type.
/// </summary>
public sealed record GetUserSubscriptionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    string? PlanId = null
) : IQuery<Result<PagedResult<UserSubscriptionListResponse>>>;
