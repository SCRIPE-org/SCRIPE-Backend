using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptionById;

namespace Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptionById;

/// <summary>Get a specific customer account subscription by ID.</summary>
/// <summary>
/// Represents the GetCustomerAccountSubscriptionByIdQuery type.
/// </summary>
public sealed record GetCustomerAccountSubscriptionByIdQuery(string Id, string TenantId)
    : IQuery<Result<CustomerAccountSubscriptionResponse>>;
