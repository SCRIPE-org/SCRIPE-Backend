using Entitlements.Application.Commands.Billing.RemoveTenantGateway;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing.RemoveTenantGateway;

/// <summary>
/// Command payload record used to execute state changes for remove tenant gateway command.
/// Contains fields such as TenantId.
/// </summary>
public sealed record RemoveTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType) : ICommand;
