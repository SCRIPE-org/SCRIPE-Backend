using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Enums;

namespace Entitlements.Application.Commands.Billing;

public record RemoveTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType) : ICommand;
