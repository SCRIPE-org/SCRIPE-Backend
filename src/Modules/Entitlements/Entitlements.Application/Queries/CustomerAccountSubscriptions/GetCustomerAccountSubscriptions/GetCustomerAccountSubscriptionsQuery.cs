using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptions;

namespace Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptions;

/// <summary>Get paginated list of customer account subscriptions for a tenant (operational view).</summary>
/// <summary>
/// Represents the GetCustomerAccountSubscriptionsQuery type.
/// </summary>
public sealed record GetCustomerAccountSubscriptionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    string? PlanId = null
) : IQuery<Result<PagedResult<CustomerAccountSubscriptionListResponse>>>;
