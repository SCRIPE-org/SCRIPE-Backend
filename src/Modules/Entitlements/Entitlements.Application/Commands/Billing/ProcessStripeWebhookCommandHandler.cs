using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Handles incoming Stripe webhook events. Single source of truth for subscription state.
///
/// Supported events:
/// - checkout.session.completed → Activate subscription, create Invoice (Paid), GRANT permissions
/// - invoice.paid               → Create Invoice for renewals (idempotent)
/// - invoice.payment_failed     → Record failed payment, transition to PastDue
/// - customer.subscription.deleted → Cancel subscription, REVOKE permissions
/// - customer.subscription.updated → Log (full sync Phase 5)
/// </summary>
public sealed class ProcessStripeWebhookCommandHandler : ICommandHandler<ProcessStripeWebhookCommand>
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;
    private readonly IFeatureCache _featureCache;
    private readonly ILogger<ProcessStripeWebhookCommandHandler> _logger;

    public ProcessStripeWebhookCommandHandler(
        IPaymentGateway paymentGateway,
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IPaymentTransactionRepository transactionRepo,
        IEditionRepository editionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        IFeatureCache featureCache,
        ILogger<ProcessStripeWebhookCommandHandler> logger)
    {
        _paymentGateway = paymentGateway;
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _transactionRepo = transactionRepo;
        _editionRepo = editionRepo;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _featureCache = featureCache;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessStripeWebhookCommand request, CancellationToken ct)
    {
        // ── Step 1: HMAC Verification ──────────────────────────────────────────
        var verification = await _paymentGateway.VerifyWebhookAsync(
            request.Payload, request.SignatureHeader, ct);

        if (!verification.IsValid)
        {
            _logger.LogWarning("Stripe webhook signature verification failed");
            return Result.Failure(Error.Validation(
                "Webhook.InvalidSignature",
                "Invalid webhook signature"));
        }

        _logger.LogInformation(
            "Stripe webhook received: {EventType} (EventId: {EventId})",
            verification.EventType, verification.EventId);

        // ── Step 2: Route by event type ────────────────────────────────────────
        try
        {
            return verification.EventType switch
            {
                "checkout.session.completed"     => await HandleCheckoutCompleted(verification, ct),
                "invoice.paid"                   => await HandleInvoicePaid(verification, ct),
                "invoice.payment_failed"         => await HandlePaymentFailed(verification, ct),
                "customer.subscription.deleted"  => await HandleSubscriptionDeleted(verification, ct),
                "customer.subscription.updated"  => await HandleSubscriptionUpdated(verification, ct),
                _                                => HandleUnknownEvent(verification)
            };
        }
        catch (Exception ex)
        {
            // Always return 200 to Stripe — never cause retries for our own processing bugs.
            // Logs are the alert mechanism; manual investigation resolves.
            _logger.LogError(ex,
                "Unhandled error processing Stripe webhook {EventType} (EventId: {EventId}): {Message}",
                verification.EventType, verification.EventId, ex.Message);
            return Result.Success();
        }
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  Event Handlers
    // ────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// checkout.session.completed
    /// Tenant completed Stripe Checkout. Activate subscription, create first Invoice.
    /// GAP-B fix: Fire SubscriptionChangedEvent to GRANT permissions.
    /// </summary>
    private async Task<Result> HandleCheckoutCompleted(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        // ── Idempotency — skip if already processed ──
        var existingTx = await _transactionRepo.GetByGatewayTransactionIdAsync(verification.EventId, ct);
        if (existingTx != null)
        {
            _logger.LogInformation(
                "checkout.session.completed already processed (EventId: {EventId}), skipping",
                verification.EventId);
            return Result.Success();
        }

        if (!verification.Metadata.TryGetValue("nexora_subscription_id", out var subIdStr) ||
            !Guid.TryParse(subIdStr, out var subscriptionId))
        {
            _logger.LogWarning(
                "checkout.session.completed missing nexora_subscription_id metadata (EventId: {EventId})",
                verification.EventId);
            return Result.Success(); // Not our checkout — ignore silently
        }

        // Use tracked query (we're about to modify it)
        var subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);
        if (subscription == null)
        {
            _logger.LogWarning(
                "Subscription {SubscriptionId} not found for checkout.session.completed",
                subscriptionId);
            return Result.Success();
        }

        // Update Stripe customer/subscription IDs
        if (verification.Metadata.TryGetValue("stripe_customer_id", out var customerId))
            subscription.StripeCustomerId = customerId;
        if (verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId))
            subscription.StripeSubscriptionId = stripeSubId;

        // ── GAP-B: Activate + grant permissions if still pending ──
        var wasActivated = false;
        if (subscription.Status == SubscriptionStatus.PendingPayment)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.IsActive = true; // M-03 fix: Ensure IsActive is set
            subscription.StartDate = DateTime.UtcNow;
            wasActivated = true;
            _logger.LogInformation(
                "Subscription {SubscriptionId} activated for Tenant {TenantId}",
                subscription.Id, subscription.TenantId);
        }

        var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");

        var invoice = await CreateInvoiceAsync(subscription, InvoiceStatus.Paid, stripeInvoiceId, ct);
        invoice.PaidAt = DateTime.UtcNow;

        await CreateTransactionAsync(invoice, subscription.TenantId,
            TransactionStatus.Succeeded, verification, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        // ── GAP-B: Fire SubscriptionChangedEvent to GRANT permissions ──
        if (wasActivated)
        {
            _featureCache.InvalidateTenant(subscription.TenantId);
            await PublishSubscriptionChangedAsync(subscription, "Active", ct);
        }

        // ── Fire InvoicePaidEvent → triggers welcome email with PDF invoice ──
        await _publisher.Publish(
            new DomainEventNotification<InvoicePaidEvent>(
                new InvoicePaidEvent(
                    InvoiceId: invoice.Id,
                    TenantId: subscription.TenantId,
                    Amount: invoice.Total,
                    GatewayTransactionId: verification.Metadata.GetValueOrDefault("stripe_transaction_id"),
                    InvoiceNumber: invoice.InvoiceNumber
                )
            ),
            ct
        );

        return Result.Success();
    }

    /// <summary>
    /// invoice.paid — Recurring renewal payment succeeded.
    /// Idempotent via StripeInvoiceId dedup.
    /// </summary>
    private async Task<Result> HandleInvoicePaid(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id")
                              ?? verification.EventId;

        // Idempotency check
        var existing = await _invoiceRepo.GetByStripeInvoiceIdAsync(stripeInvoiceId, ct);
        if (existing != null)
        {
            _logger.LogInformation(
                "invoice.paid for Stripe invoice {StripeInvoiceId} already processed, skipping",
                stripeInvoiceId);
            return Result.Success();
        }

        TenantSubscription? subscription = null;
        if (verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId) &&
            !string.IsNullOrEmpty(stripeSubId))
        {
            subscription = await _subscriptionRepo.GetByStripeSubscriptionIdAsync(stripeSubId, ct);
        }

        if (subscription == null)
        {
            _logger.LogWarning(
                "No subscription found for invoice.paid (EventId: {EventId})",
                verification.EventId);
            return Result.Success();
        }

        // M-04 fix: Track pre-mutation state to avoid firing redundant events on normal renewals
        var wasPastDue = subscription.Status == SubscriptionStatus.PastDue;

        // If subscription was PastDue and payment succeeded, restore to Active
        if (wasPastDue)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.GracePeriodEndsAt = null;
            _logger.LogInformation(
                "Subscription {SubscriptionId} restored from PastDue → Active after payment (Tenant: {TenantId})",
                subscription.Id, subscription.TenantId);
        }

        var invoice = await CreateInvoiceAsync(subscription, InvoiceStatus.Paid, stripeInvoiceId, ct);
        invoice.PaidAt = DateTime.UtcNow;

        await CreateTransactionAsync(invoice, subscription.TenantId,
            TransactionStatus.Succeeded, verification, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        // ── Publish InvoicePaidEvent for email notification ──
        await _publisher.Publish(
            new DomainEventNotification<InvoicePaidEvent>(
                new InvoicePaidEvent(
                    InvoiceId: invoice.Id,
                    TenantId: subscription.TenantId,
                    Amount: invoice.Total,
                    GatewayTransactionId: verification.Metadata.GetValueOrDefault("stripe_transaction_id"),
                    InvoiceNumber: invoice.InvoiceNumber
                )
            ),
            ct
        );

        // Only re-grant permissions if restored from PastDue (not on every renewal)
        if (wasPastDue)
        {
            _featureCache.InvalidateTenant(subscription.TenantId);
            await PublishSubscriptionChangedAsync(subscription, "Active", ct);
        }

        return Result.Success();
    }

    /// <summary>
    /// invoice.payment_failed — Payment failed.
    /// Transition Active → PastDue using edition's grace period.
    /// </summary>
    private async Task<Result> HandlePaymentFailed(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        TenantSubscription? subscription = null;
        if (verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId) &&
            !string.IsNullOrEmpty(stripeSubId))
        {
            subscription = await _subscriptionRepo.GetByStripeSubscriptionIdAsync(stripeSubId, ct);
        }

        if (subscription == null)
        {
            _logger.LogWarning(
                "No subscription found for invoice.payment_failed (EventId: {EventId})",
                verification.EventId);
            return Result.Success();
        }

        // H-05 fix: Idempotency guard — prevent duplicate records on Stripe retries
        var existingTransaction = await _invoiceRepo.GetByStripeInvoiceIdAsync(
            verification.Metadata.GetValueOrDefault("stripe_invoice_id") ?? verification.EventId, ct);
        if (existingTransaction != null)
        {
            _logger.LogInformation(
                "Duplicate invoice.payment_failed event skipped (EventId: {EventId})",
                verification.EventId);
            return Result.Success();
        }

        var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");
        var invoice = await CreateInvoiceAsync(subscription, InvoiceStatus.Pending, stripeInvoiceId, ct);

        var failureReason = verification.Metadata.GetValueOrDefault("failure_reason") ?? "Payment failed";
        await CreateTransactionAsync(invoice, subscription.TenantId,
            TransactionStatus.Failed, verification, ct, failureReason);

        // Transition Active → PastDue with edition-aware grace period
        if (subscription.Status == SubscriptionStatus.Active)
        {
            subscription.Status = SubscriptionStatus.PastDue;

            // Use edition's GracePeriodDays instead of hardcoded 7
            var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
            var graceDays = edition?.GracePeriodDays ?? 7;
            subscription.GracePeriodEndsAt = DateTime.UtcNow.AddDays(graceDays);

            _logger.LogWarning(
                "Subscription {SubscriptionId} → PastDue (Tenant: {TenantId}, Grace: {GraceDays}d until: {GraceEnd})",
                subscription.Id, subscription.TenantId, graceDays, subscription.GracePeriodEndsAt);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(subscription.TenantId);

        return Result.Success();
    }

    /// <summary>
    /// customer.subscription.deleted — Stripe canceled the subscription.
    /// GAP-C fix: Fire SubscriptionChangedEvent to REVOKE permissions.
    /// </summary>
    private async Task<Result> HandleSubscriptionDeleted(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        if (!verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId) ||
            string.IsNullOrEmpty(stripeSubId))
            return Result.Success();

        var subscription = await _subscriptionRepo.GetByStripeSubscriptionIdAsync(stripeSubId, ct);
        if (subscription == null || subscription.Status == SubscriptionStatus.Canceled)
            return Result.Success();

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.IsActive = false; // L-01 fix: Ensure IsActive tracks status
        subscription.EndDate = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Subscription {SubscriptionId} canceled via Stripe webhook (Tenant: {TenantId})",
            subscription.Id, subscription.TenantId);

        // ── GAP-C: Fire SubscriptionChangedEvent to REVOKE permissions ──
        _featureCache.InvalidateTenant(subscription.TenantId);
        await PublishSubscriptionChangedAsync(subscription, "Canceled", ct);

        return Result.Success();
    }

    /// <summary>
    /// customer.subscription.updated — Phase 5 will add full sync logic.
    /// </summary>
    private async Task<Result> HandleSubscriptionUpdated(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        _logger.LogInformation(
            "customer.subscription.updated received (EventId: {EventId})",
            verification.EventId);

        // ── Idempotency: use transaction repo (same pattern as other handlers) ──
        var existingTx = await _transactionRepo.GetByGatewayTransactionIdAsync(verification.EventId, ct);
        if (existingTx != null)
        {
            _logger.LogInformation("Duplicate subscription.updated event {EventId}, skipping", verification.EventId);
            return Result.Success();
        }

        // ── Extract Stripe subscription ID from metadata ──
        if (!verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId)
            || string.IsNullOrEmpty(stripeSubId))
        {
            _logger.LogWarning("subscription.updated: no stripe_subscription_id in metadata, skipping");
            return Result.Success();
        }

        // ── Find local subscription ──
        var subscription = await _subscriptionRepo.GetByStripeSubscriptionIdAsync(stripeSubId, ct);
        if (subscription == null)
        {
            _logger.LogWarning(
                "subscription.updated: No local subscription found for Stripe sub {StripeSubId}",
                stripeSubId);
            return Result.Success();
        }

        // ── Map Stripe status to internal status ──
        // Stripe sends: incomplete, incomplete_expired, trialing, active, past_due, canceled, unpaid, paused
        var stripeStatus = verification.Metadata.GetValueOrDefault("stripe_status", "");
        if (string.IsNullOrEmpty(stripeStatus))
        {
            // Try to parse from raw JSON if not in metadata
            try
            {
                using var jsonDoc = System.Text.Json.JsonDocument.Parse(verification.RawJson);
                var root = jsonDoc.RootElement;
                if (root.TryGetProperty("data", out var data)
                    && data.TryGetProperty("object", out var obj))
                {
                    if (obj.TryGetProperty("status", out var statusProp))
                    {
                        stripeStatus = statusProp.GetString() ?? "";
                    }
                    // Also check cancel_at_period_end
                    if (obj.TryGetProperty("cancel_at_period_end", out var cancelProp) && cancelProp.GetBoolean())
                    {
                        stripeStatus = "canceling"; // Custom status: will cancel at period end
                    }
                }
            }
            catch
            {
                _logger.LogWarning("subscription.updated: Could not parse Stripe status from raw JSON");
            }
        }

        var previousStatus = subscription.Status;
        var statusChanged = false;

        switch (stripeStatus.ToLowerInvariant())
        {
            case "past_due":
                if (subscription.Status != SubscriptionStatus.PastDue)
                {
                    subscription.Status = SubscriptionStatus.PastDue;
                    subscription.IsActive = true; // Still accessible during grace period
                    statusChanged = true;
                }
                break;

            case "unpaid":
                if (subscription.Status != SubscriptionStatus.Suspended)
                {
                    subscription.Status = SubscriptionStatus.Suspended;
                    subscription.IsActive = false;
                    statusChanged = true;
                }
                break;

            case "active":
                if (subscription.Status is SubscriptionStatus.PastDue or SubscriptionStatus.Suspended)
                {
                    subscription.Status = SubscriptionStatus.Active;
                    subscription.IsActive = true;
                    statusChanged = true;
                }
                break;

            case "canceling":
                // User or admin requested cancel at period end — log it but keep active
                _logger.LogInformation(
                    "Subscription {SubId} set to cancel at period end",
                    subscription.Id);
                break;

            default:
                _logger.LogDebug(
                    "subscription.updated: Unhandled Stripe status '{Status}' for sub {SubId}",
                    stripeStatus, subscription.Id);
                break;
        }

        if (statusChanged)
        {
            await _unitOfWork.SaveChangesAsync(ct);
            _featureCache.InvalidateTenant(subscription.TenantId);

            _logger.LogInformation(
                "Subscription {SubId} status synced: {OldStatus} → {NewStatus}",
                subscription.Id, previousStatus, subscription.Status);

            // Publish event for permission sync
            if (subscription.Status is SubscriptionStatus.Suspended or SubscriptionStatus.PastDue)
            {
                await PublishSubscriptionChangedAsync(subscription, subscription.Status.ToString(), ct);
            }
        }

        return Result.Success();
    }

    private Result HandleUnknownEvent(WebhookVerificationResult verification)
    {
        _logger.LogDebug(
            "Ignoring unhandled Stripe event type: {EventType} (EventId: {EventId})",
            verification.EventType, verification.EventId);
        return Result.Success();
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  Helpers
    // ────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Publishes SubscriptionChangedEvent with the subscription's edition features.
    /// Used after payment success (grant) or cancellation (revoke).
    /// </summary>
    private async Task PublishSubscriptionChangedAsync(
        TenantSubscription subscription, string status, CancellationToken ct)
    {
        var effectiveFeatures = new Dictionary<string, string>();

        // For revocations, send empty features (handler will remove all permissions)
        // For grants, resolve the edition's features
        if (status is not ("Canceled" or "Expired"))
        {
            var editionWithFeatures = await _editionRepo.GetWithFeaturesAsync(subscription.EditionId, ct);
            if (editionWithFeatures?.Features != null)
            {
                foreach (var ef in editionWithFeatures.Features)
                {
                    if (!string.IsNullOrEmpty(ef.Feature?.Name))
                        effectiveFeatures[ef.Feature.Name] = ef.Value;
                }
            }
        }

        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: subscription.TenantId,
                    EditionId: subscription.EditionId,
                    EditionName: null, // Will be resolved by the handler
                    EndDate: subscription.EndDate,
                    EffectiveFeatures: effectiveFeatures,
                    SubscriptionStatus: status
                )
            ),
            ct
        );

        _logger.LogInformation(
            "Published SubscriptionChangedEvent for Tenant {TenantId} with status {Status}",
            subscription.TenantId, status);
    }

    private async Task<Invoice> CreateInvoiceAsync(
        TenantSubscription subscription,
        InvoiceStatus status,
        string? stripeInvoiceId,
        CancellationToken ct)
    {
        var seq = await _invoiceRepo.GetNextSequenceNumberAsync(ct);
        var invoiceNumber = $"INV-{DateTime.UtcNow:yyyy}-{seq:D5}";

        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            TenantId = subscription.TenantId,
            SubscriptionId = subscription.Id,
            InvoiceNumber = invoiceNumber,
            Currency = subscription.Currency,
            SubTotal = subscription.TotalAmount,
            DiscountAmount = subscription.PromotionDiscount,
            TaxAmount = 0m,
            Total = Math.Max(0m, subscription.TotalAmount - subscription.PromotionDiscount), // L-02: Guard against negative totals
            Status = status,
            BillingCycle = BillingCycleHelper.ToBillingCycle(subscription.Type),
            StripeInvoiceId = stripeInvoiceId,
            LineItems = new List<InvoiceLineItem>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    Description = $"{subscription.Edition?.Name ?? "Subscription"} — {subscription.Type}",
                    Quantity = 1,
                    UnitPrice = subscription.TotalAmount,
                    Total = subscription.TotalAmount,
                }
            }
        };

        await _invoiceRepo.AddAsync(invoice, ct);
        return invoice;
    }

    private async Task CreateTransactionAsync(
        Invoice invoice,
        Guid tenantId,
        TransactionStatus status,
        WebhookVerificationResult verification,
        CancellationToken ct,
        string? failureReason = null)
    {
        var rawJson = verification.RawJson;
        var tx = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoice.Id,
            TenantId = tenantId,
            Gateway = PaymentGatewayType.Stripe,
            GatewayTransactionId = verification.EventId,
            GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id"),
            Amount = invoice.Total,
            Currency = invoice.Currency,
            Status = status,
            FailureReason = failureReason,
            // L-03: Increased truncation limit to preserve failure diagnostic info
            GatewayResponse = rawJson?.Length > 4000 ? rawJson[..4000] : rawJson,
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(tx, ct);
    }
}
