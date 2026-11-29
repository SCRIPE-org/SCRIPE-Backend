using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.EventHandlers;

/// <summary>
/// VEN-01B. The single entry point for quota provisioning: every subscription lifecycle change
/// reaches quota through <see cref="SubscriptionChangedEvent"/>, the same way permissions already do.
///
/// Before this, <c>IQuotaCounterProvisioner.ProvisionAsync</c> was called imperatively from five
/// hand-picked sites while the event had seventeen publishers. The twelve remaining paths changed a
/// subscription without touching quota, and the gap was invisible: a missing counter row makes
/// <c>TryReserveSlotAsync</c> report "no quota regime provisioned" and grant the request, which
/// looks exactly like a tenant with no limit.
///
/// The most consequential of those twelve was the paid self-service path.
/// <c>AssignEditionSelfServiceCommandHandler</c> creates the subscription as <c>PendingPayment</c>,
/// so <c>AssignEditionCommandHandler</c>'s Active-or-Trialing gate skipped provisioning; Stripe's
/// webhook then activated it by publishing this event and never provisioned. Every paying
/// self-service customer therefore ran with no counter rows at all. Riding the event closes that by
/// construction rather than by remembering — a new lifecycle path inherits provisioning for free,
/// which is the whole reason for moving.
///
/// Deliberately NOT idempotent-by-deduplication. Redelivery is normal, and safety comes from the
/// operations themselves: <c>UpsertLimitsAsync</c> writes limits only and cannot erase usage
/// (VEN-01A / D-Q4), and <c>RevokeAsync</c> is a plain assignment. Adding a dedupe store here would
/// buy nothing and introduce a second source of truth about what a tenant is entitled to.
/// </summary>
public sealed class SubscriptionQuotaProvisioningHandler
    : IDomainEventHandler<SubscriptionChangedEvent>
{
    private readonly IQuotaCounterProvisioner _quotaProvisioner;
    private readonly ITenantHierarchyService _hierarchyService;
    private readonly ILogger<SubscriptionQuotaProvisioningHandler> _logger;

    public SubscriptionQuotaProvisioningHandler(
        IQuotaCounterProvisioner quotaProvisioner,
        ITenantHierarchyService hierarchyService,
        ILogger<SubscriptionQuotaProvisioningHandler> logger
    )
    {
        _quotaProvisioner = quotaProvisioner;
        _hierarchyService = hierarchyService;
        _logger = logger;
    }

    public async Task Handle(
        DomainEventNotification<SubscriptionChangedEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var e = notification.Event;

        try
        {
            if (e.IsRevocation)
            {
                // Canceled / Expired / Suspended / PendingPayment. PendingPayment belongs here
                // because it is the state a subscription sits in BEFORE payment confirms — granting
                // quota then would hand out entitlements for a subscription nobody has paid for.
                // The webhook publishes Active on confirmation, which provisions below.
                await _quotaProvisioner.RevokeAsync(e.TenantId, cancellationToken);
                return;
            }

            // The event carries everything except the parent, which pool mode (shared/separate)
            // depends on — resolved the same way AssignEditionCommandHandler does.
            var parentTenantId = await _hierarchyService.GetParentTenantIdAsync(
                e.TenantId,
                cancellationToken
            );

            await _quotaProvisioner.ProvisionAsync(
                e.TenantId,
                e.EffectiveFeatures,
                parentTenantId,
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            // The subscription is already committed by the time this event is published, so throwing
            // would surface a quota bookkeeping problem as a failed subscription operation — strictly
            // the worse outcome. Limits are recoverable by re-provisioning or by VEN-11's
            // reconciliation sweep; a customer's failed upgrade is not.
            //
            // Logged with the tenant AND the feature names so the missing provision is diagnosable
            // from the log alone. Values are omitted: names identify what should have been written,
            // while values are commercial terms that do not belong in an error log.
            _logger.LogError(
                ex,
                "Quota provisioning failed for Tenant {TenantId} (status {SubscriptionStatus}, edition {EditionName}). "
                    + "Features: {FeatureNames}. The subscription change itself succeeded; quota limits for this "
                    + "tenant are now stale and must be re-provisioned.",
                e.TenantId,
                e.SubscriptionStatus,
                e.EditionName ?? "(unnamed)",
                string.Join(", ", e.EffectiveFeatures.Keys)
            );
        }
    }
}
