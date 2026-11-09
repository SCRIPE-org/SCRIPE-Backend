using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Billing.RemoveTenantGateway;

namespace Entitlements.Application.Commands.Billing.RemoveTenantGateway;

/// <summary>
/// Command payload record used to execute state changes for remove tenant gateway command.
/// Contains fields such as TenantId.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: HTTP DELETE/removal of payment gateway configuration from tenant"
)]
public sealed record RemoveTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType)
    : ICommand;
