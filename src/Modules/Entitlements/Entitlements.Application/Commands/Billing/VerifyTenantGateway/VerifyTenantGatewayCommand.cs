using Entitlements.Application.Commands.Billing.VerifyTenantGateway;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing.VerifyTenantGateway;

public sealed record VerifyTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType) : ICommand<bool>;
