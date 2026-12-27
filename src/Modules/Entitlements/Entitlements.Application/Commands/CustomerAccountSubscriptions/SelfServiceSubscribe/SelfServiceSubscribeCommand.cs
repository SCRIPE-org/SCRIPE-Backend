using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.SelfServiceSubscribe;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.SelfServiceSubscribe;

/// <summary>
/// Self-service subscription: end-user subscribes to a tenant plan via Stripe Connect checkout.
/// Creates a PendingPayment subscription — activated by the Connect webhook after payment.
/// Uses PlanName (stable) instead of encrypted PlanId (non-deterministic across requests).
/// </summary>
public sealed record SelfServiceSubscribeCommand(
    Guid TenantId,
    Guid CustomerAccountId,
    string PlanName,
    string BillingCycle
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["CustomerAccountSubscriptions:"];
}
