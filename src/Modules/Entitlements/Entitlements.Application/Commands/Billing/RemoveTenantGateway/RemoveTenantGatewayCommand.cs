using Entitlements.Application.Commands.Billing.RemoveTenantGateway;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Billing.RemoveTenantGateway;

/// <summary>
/// Command payload record used to execute state changes for remove tenant gateway command.
/// Contains fields such as TenantId.
/// </summary>
[NaturallyIdempotent("Natural idempotency: HTTP DELETE/removal of payment gateway configuration from tenant")]
public sealed record RemoveTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType) : ICommand;
