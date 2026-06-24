using Entitlements.Application.Commands.Billing.RemoveTenantGateway;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing.RemoveTenantGateway;

/// <summary>
/// Command to remove tenant gateway.
/// </summary>
public sealed record RemoveTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType) : ICommand;
