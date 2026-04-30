using Core.Application.Messaging;
using Core.Domain.Enums;

namespace Entitlements.Application.Commands.Billing;

public record VerifyTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType) : ICommand<bool>;
