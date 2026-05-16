using AstraFlow.Mediator;
using Core.Domain.Enums;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing;

public record VerifyTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType) : IRequest<Result<bool>>;
