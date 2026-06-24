using Entitlements.Application.Queries.Billing.GetTenantGateways;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs.Billing;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Billing.GetTenantGateways;

/// <summary>
/// Query criteria record used to fetch records for get tenant gateways query.
/// Contains fields such as TenantId.
/// </summary>
public sealed record GetTenantGatewaysQuery(Guid TenantId) : IQuery<Result<IReadOnlyList<TenantGatewayResponse>>>;
