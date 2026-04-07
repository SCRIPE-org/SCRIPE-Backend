using Core.Application.Abstractions.Payment;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Stripe;
using System.Text.Json;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Processes Stripe webhook events with idempotency guarantees.
///
/// Security guarantees:
/// - Signature verified before processing (done in controller via IPaymentGateway)
/// - Idempotent: ProcessedWebhookEvent table prevents double-processing
/// - Quick return: dispatches domain events asynchronously
/// </summary>
public class StripeWebhookHandler
{
    private readonly EntitlementsDbContext _db;
    private readonly IPaymentGateway _gateway;
    private readonly IMediator _mediator;
    private readonly ILogger<StripeWebhookHandler> _logger;

    public StripeWebhookHandler(
        EntitlementsDbContext db,
        IPaymentGateway gateway,
        IMediator mediator,
        ILogger<StripeWebhookHandler> logger)
    {
        _db = db;
        _gateway = gateway;
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Processes a verified webhook event.
    /// Returns true if processed successfully, false if skipped (already processed or error).
    /// </summary>
    public async Task<bool> ProcessAsync(WebhookEventResult webhookEvent, CancellationToken ct = default)
    {
        // ── Idempotency Check ──
        var alreadyProcessed = await _db.ProcessedWebhookEvents
            .AnyAsync(e => e.Provider == "stripe" && e.EventId == webhookEvent.EventId, ct);

        if (alreadyProcessed)
        {
            _logger.LogInformation("Skipping already processed webhook event {EventId}", webhookEvent.EventId);
            return true;
        }

        var processedEvent = new ProcessedWebhookEvent
        {
            Id = Guid.NewGuid(),
            Provider = "stripe",
            EventId = webhookEvent.EventId,
            EventType = webhookEvent.EventType,
            ProcessedAt = DateTime.UtcNow,
            Succeeded = false,
        };

        try
        {
            await DispatchEventAsync(webhookEvent, ct);

            processedEvent.Succeeded = true;
            _db.ProcessedWebhookEvents.Add(processedEvent);
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Successfully processed webhook event {EventId} ({EventType})",
                webhookEvent.EventId, webhookEvent.EventType);

            return true;
        }
        catch (Exception ex)
        {
            processedEvent.ErrorMessage = ex.Message.Length > 2000
                ? ex.Message[..2000]
                : ex.Message;
            processedEvent.Succeeded = false;

            _db.ProcessedWebhookEvents.Add(processedEvent);
            await _db.SaveChangesAsync(ct);

            _logger.LogError(ex,
                "Failed to process webhook event {EventId} ({EventType}): {Error}",
                webhookEvent.EventId, webhookEvent.EventType, ex.Message);

            return false;
        }
    }

    /// <summary>
    /// Routes the webhook event to the appropriate handler based on event type.
    /// </summary>
    private async Task DispatchEventAsync(WebhookEventResult evt, CancellationToken ct)
    {
        // Re-construct the Stripe event to get typed data object
        var stripeEvent = EventUtility.ParseEvent(evt.RawJson);
        if (stripeEvent?.Data?.Object == null)
        {
            _logger.LogWarning("Could not parse event data for {EventType}", evt.EventType);
            return;
        }

        switch (evt.EventType)
        {
            case "checkout.session.completed":
                if (stripeEvent.Data.Object is Stripe.Checkout.Session session)
                    await HandleCheckoutCompletedAsync(session, ct);
                break;

            case "invoice.paid":
                if (stripeEvent.Data.Object is Stripe.Invoice paidInvoice)
                    await HandleInvoicePaidAsync(paidInvoice, ct);
                break;

            case "invoice.payment_failed":
                if (stripeEvent.Data.Object is Stripe.Invoice failedInvoice)
                    await HandlePaymentFailedAsync(failedInvoice, ct);
                break;

            case "customer.subscription.updated":
                if (stripeEvent.Data.Object is Stripe.Subscription updatedSub)
                    await HandleSubscriptionUpdatedAsync(updatedSub, ct);
                break;

            case "customer.subscription.deleted":
                if (stripeEvent.Data.Object is Stripe.Subscription deletedSub)
                    await HandleSubscriptionDeletedAsync(deletedSub, ct);
                break;

            case "charge.refunded":
                if (stripeEvent.Data.Object is Stripe.Charge refundedCharge)
                    await HandleChargeRefundedAsync(refundedCharge, ct);
                break;

            case "charge.dispute.created":
                if (stripeEvent.Data.Object is Stripe.Dispute dispute)
                    await HandleDisputeCreatedAsync(dispute, ct);
                break;

            default:
                _logger.LogDebug("Unhandled webhook event type: {EventType}", evt.EventType);
                break;
        }
    }

    // ── Event Handlers ──

    private async Task HandleCheckoutCompletedAsync(Stripe.Checkout.Session session, CancellationToken ct)
    {
        if (session.Metadata == null) return;

        if (session.Metadata.TryGetValue("tenant_id", out var tenantIdStr) &&
            Guid.TryParse(tenantIdStr, out var tenantId))
        {
            var editionId = session.Metadata.TryGetValue("edition_id", out var eid) && Guid.TryParse(eid, out var parsedEid)
                ? parsedEid
                : Guid.Empty;

            if (!string.IsNullOrEmpty(session.SubscriptionId))
            {
                var subscription = await _db.TenantSubscriptions
                    .FirstOrDefaultAsync(s => s.StripeSubscriptionId == session.SubscriptionId, ct);

                if (subscription != null)
                {
                    subscription.Status = SubscriptionStatus.Active;
                    subscription.StripeCustomerId = session.CustomerId;
                    await _db.SaveChangesAsync(ct);
                }

                await _mediator.Publish(new SubscriptionActivatedEvent(
                    tenantId,
                    subscription?.Id ?? Guid.Empty,
                    editionId), ct);
            }
        }
    }

    private async Task HandleInvoicePaidAsync(Stripe.Invoice invoiceData, CancellationToken ct)
    {
        var subscription = await _db.TenantSubscriptions
            .FirstOrDefaultAsync(s => s.StripeSubscriptionId == invoiceData.SubscriptionId, ct);

        if (subscription != null)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.DunningAttempt = 0;
            subscription.LastPaymentFailureReason = null;
            subscription.NextRetryAt = null;
            subscription.StripeInvoiceId = invoiceData.Id;

            await _db.SaveChangesAsync(ct);

            await _mediator.Publish(new SubscriptionRenewedEvent(
                subscription.TenantId,
                subscription.Id,
                subscription.CurrentPeriodEnd ?? DateTime.UtcNow.AddMonths(1)), ct);

            var currency = Enum.TryParse<Core.Domain.Enums.Currency>(
                invoiceData.Currency?.ToUpperInvariant(), out var c)
                ? c : Core.Domain.Enums.Currency.USD;

            await _mediator.Publish(new PaymentSucceededEvent(
                subscription.TenantId,
                invoiceData.PaymentIntentId ?? string.Empty,
                invoiceData.Total / 100m,
                currency,
                invoiceData.Id), ct);
        }
    }

    private async Task HandlePaymentFailedAsync(Stripe.Invoice invoiceData, CancellationToken ct)
    {
        var subscription = await _db.TenantSubscriptions
            .FirstOrDefaultAsync(s => s.StripeSubscriptionId == invoiceData.SubscriptionId, ct);

        if (subscription != null)
        {
            subscription.Status = SubscriptionStatus.PastDue;
            subscription.DunningAttempt++;
            subscription.LastPaymentAttemptAt = DateTime.UtcNow;
            subscription.LastPaymentFailureReason =
                invoiceData.LastFinalizationError?.Message ?? "Payment failed";

            await _db.SaveChangesAsync(ct);

            await _mediator.Publish(new SubscriptionPastDueEvent(
                subscription.TenantId,
                subscription.Id,
                subscription.DunningAttempt,
                subscription.LastPaymentFailureReason), ct);

            await _mediator.Publish(new PaymentFailedEvent(
                subscription.TenantId,
                invoiceData.PaymentIntentId ?? string.Empty,
                subscription.LastPaymentFailureReason,
                subscription.DunningAttempt), ct);
        }
    }

    private async Task HandleSubscriptionUpdatedAsync(Stripe.Subscription subData, CancellationToken ct)
    {
        var subscription = await _db.TenantSubscriptions
            .FirstOrDefaultAsync(s => s.StripeSubscriptionId == subData.Id, ct);

        if (subscription != null)
        {
            subscription.CurrentPeriodStart = subData.CurrentPeriodStart;
            subscription.CurrentPeriodEnd = subData.CurrentPeriodEnd;

            var newStatus = MapStripeStatus(subData.Status);
            if (subscription.Status != newStatus)
            {
                subscription.Status = newStatus;
            }

            await _db.SaveChangesAsync(ct);
        }
    }

    private async Task HandleSubscriptionDeletedAsync(Stripe.Subscription subData, CancellationToken ct)
    {
        var subscription = await _db.TenantSubscriptions
            .FirstOrDefaultAsync(s => s.StripeSubscriptionId == subData.Id, ct);

        if (subscription != null)
        {
            subscription.Status = SubscriptionStatus.Canceled;
            await _db.SaveChangesAsync(ct);

            await _mediator.Publish(new SubscriptionCanceledEvent(
                subscription.TenantId,
                subscription.Id,
                "Canceled via Stripe",
                true), ct);
        }
    }

    private async Task HandleChargeRefundedAsync(Stripe.Charge chargeData, CancellationToken ct)
    {
        var currency = Enum.TryParse<Core.Domain.Enums.Currency>(
            chargeData.Currency?.ToUpperInvariant(), out var c)
            ? c : Core.Domain.Enums.Currency.USD;

        await _mediator.Publish(new RefundProcessedEvent(
            Guid.Empty,
            chargeData.Id,
            chargeData.AmountRefunded / 100m,
            currency,
            chargeData.Metadata?.GetValueOrDefault("reason") ?? "Refund"), ct);
    }

    private async Task HandleDisputeCreatedAsync(Stripe.Dispute disputeData, CancellationToken ct)
    {
        var currency = Enum.TryParse<Core.Domain.Enums.Currency>(
            disputeData.Currency?.ToUpperInvariant(), out var c)
            ? c : Core.Domain.Enums.Currency.USD;

        await _mediator.Publish(new DisputeCreatedEvent(
            Guid.Empty,
            disputeData.Id,
            disputeData.ChargeId,
            disputeData.Amount / 100m,
            currency,
            disputeData.Reason ?? "Unknown"), ct);
    }

    // ── Status Mapping ──

    private static SubscriptionStatus MapStripeStatus(string stripeStatus) => stripeStatus switch
    {
        "active" => SubscriptionStatus.Active,
        "trialing" => SubscriptionStatus.Trialing,
        "past_due" => SubscriptionStatus.PastDue,
        "canceled" => SubscriptionStatus.Canceled,
        "unpaid" => SubscriptionStatus.Suspended,
        "incomplete" => SubscriptionStatus.PastDue,
        "incomplete_expired" => SubscriptionStatus.Expired,
        _ => SubscriptionStatus.Active,
    };
}
