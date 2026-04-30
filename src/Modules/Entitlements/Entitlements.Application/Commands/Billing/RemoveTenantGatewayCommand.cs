using Core.Application.Messaging;
using Core.Domain.Enums;

namespace Entitlements.Application.Commands.Billing;

public record RemoveTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType) : ICommand;
