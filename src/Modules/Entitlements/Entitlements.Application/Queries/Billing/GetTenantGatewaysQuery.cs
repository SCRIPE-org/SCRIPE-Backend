using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs.Billing;

namespace Entitlements.Application.Queries.Billing;

public record GetTenantGatewaysQuery(Guid TenantId) : IQuery<IReadOnlyList<TenantGatewayResponse>>;
