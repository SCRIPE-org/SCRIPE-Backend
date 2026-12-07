using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Billing.CancelStripeSubscription;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Billing.CancelStripeSubscription;

/// <summary>
/// Cancels a tenant's Stripe subscription.
/// If Immediately is true, cancels now and sets status to Canceled.
/// If false, Stripe cancels at the end of the current billing period.
/// </summary>
public sealed record CancelStripeSubscriptionCommand(string TenantId, bool Immediately)
    : ICommand,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "billing.manage";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
