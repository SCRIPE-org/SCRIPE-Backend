using AstraFlow.Mediator;
using Entitlements.Application.DTOs.Billing;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Billing;

public record GetTenantGatewaysQuery(Guid TenantId) : IRequest<Result<IReadOnlyList<TenantGatewayResponse>>>;
