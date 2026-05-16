using AstraFlow.Mediator;
using Core.Domain.Enums;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing;

public record RemoveTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType) : IRequest<Result>;
