using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Billing.VerifyTenantGateway;

namespace Entitlements.Application.Commands.Billing.VerifyTenantGateway;

/// <summary>
/// Command payload record used to execute state changes for verify tenant gateway command.
/// Contains fields such as TenantId.
/// </summary>
public sealed record VerifyTenantGatewayCommand(Guid TenantId, PaymentGatewayType GatewayType)
    : ICommand<bool>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
