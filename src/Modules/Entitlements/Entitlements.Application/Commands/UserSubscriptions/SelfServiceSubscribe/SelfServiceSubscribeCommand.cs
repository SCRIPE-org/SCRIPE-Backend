using Entitlements.Application.Commands.UserSubscriptions.SelfServiceSubscribe;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.UserSubscriptions.SelfServiceSubscribe;

/// <summary>
/// Self-service subscription: end-user subscribes to a tenant plan via Stripe Connect checkout.
/// Creates a PendingPayment subscription — activated by the Connect webhook after payment.
/// Uses PlanName (stable) instead of encrypted PlanId (non-deterministic across requests).
/// </summary>
public sealed record SelfServiceSubscribeCommand(
    Guid TenantId,
    Guid UserId,
    string PlanName,
    string BillingCycle
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
}
