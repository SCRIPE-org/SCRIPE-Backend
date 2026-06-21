using Entitlements.Application.Queries.Billing.GetTenantGateways;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs.Billing;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Billing.GetTenantGateways;

public sealed record GetTenantGatewaysQuery(Guid TenantId) : IQuery<Result<IReadOnlyList<TenantGatewayResponse>>>;
