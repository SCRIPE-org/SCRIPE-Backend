using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs.Billing;
using Entitlements.Application.Queries.Billing.GetTenantGateways;

namespace Entitlements.Application.Queries.Billing.GetTenantGateways;

/// <summary>
/// Query criteria record used to fetch records for get tenant gateways query.
/// Contains fields such as TenantId.
/// </summary>
public sealed record GetTenantGatewaysQuery(Guid TenantId)
    : IQuery<Result<IReadOnlyList<TenantGatewayResponse>>>;
