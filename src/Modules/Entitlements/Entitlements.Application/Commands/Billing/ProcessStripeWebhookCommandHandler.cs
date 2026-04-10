using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Handles incoming Stripe webhook events. Single source of truth for subscription state.
/// 
/// Supported events:
/// - checkout.session.completed → Activate subscription, create Invoice (Paid)
/// - invoice.paid               → Create Invoice for renewals (idempotent)
/// - invoice.payment_failed     → Record failed payment, transition to PastDue
/// - customer.subscription.deleted → Cancel subscription
/// - customer.subscription.updated → Log (full sync Phase 5)
/// </summary>
public sealed class ProcessStripeWebhookCommandHandler : ICommandHandler<ProcessStripeWebhookCommand>
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILogger<ProcessStripeWebhookCommandHandler> _logger;

    public ProcessStripeWebhookCommandHandler(
        IPaymentGateway paymentGateway,
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IPaymentTransactionRepository transactionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger<ProcessStripeWebhookCommandHandler> logger)
    {
        _paymentGateway = paymentGateway;
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _transactionRepo = transactionRepo;
        _unitOfWork = unitOfWork;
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
    /// Gap 7 fix: idempotency via existing transaction check.
    /// Gap 8 fix: capture stripe_invoice_id from metadata.
    /// </summary>
    private async Task<Result> HandleCheckoutCompleted(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        // ── Gap 7: Idempotency — skip if already processed ──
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

        // Activate if still pending
        if (subscription.Status == SubscriptionStatus.PendingPayment)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.StartDate = DateTime.UtcNow;
            _logger.LogInformation(
                "Subscription {SubscriptionId} activated for Tenant {TenantId}",
                subscription.Id, subscription.TenantId);
        }

        // ── Gap 8: capture StripeInvoiceId on first invoice ──
        var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");

        var invoice = await CreateInvoiceAsync(subscription, InvoiceStatus.Paid, stripeInvoiceId, ct);
        invoice.PaidAt = DateTime.UtcNow;

        await CreateTransactionAsync(invoice, subscription.TenantId,
            TransactionStatus.Succeeded, verification, ct);

        await _unitOfWork.SaveChangesAsync(ct);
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

        // ── Gap 6: direct lookup by StripeSubscriptionId ──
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

        var invoice = await CreateInvoiceAsync(subscription, InvoiceStatus.Paid, stripeInvoiceId, ct);
        invoice.PaidAt = DateTime.UtcNow;

        await CreateTransactionAsync(invoice, subscription.TenantId,
            TransactionStatus.Succeeded, verification, ct);

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>
    /// invoice.payment_failed — Payment failed.
    /// Transition Active → PastDue with 7-day grace period.
    /// </summary>
    private async Task<Result> HandlePaymentFailed(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        // ── Gap 6: direct lookup ──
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

        var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");
        var invoice = await CreateInvoiceAsync(subscription, InvoiceStatus.Pending, stripeInvoiceId, ct);

        var failureReason = verification.Metadata.GetValueOrDefault("failure_reason") ?? "Payment failed";
        await CreateTransactionAsync(invoice, subscription.TenantId,
            TransactionStatus.Failed, verification, ct, failureReason);

        // Transition Active → PastDue
        if (subscription.Status == SubscriptionStatus.Active)
        {
            subscription.Status = SubscriptionStatus.PastDue;
            subscription.GracePeriodEndsAt = DateTime.UtcNow.AddDays(7);
            _logger.LogWarning(
                "Subscription {SubscriptionId} → PastDue (Tenant: {TenantId}, Grace until: {GraceEnd})",
                subscription.Id, subscription.TenantId, subscription.GracePeriodEndsAt);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>
    /// customer.subscription.deleted — Stripe canceled the subscription.
    /// </summary>
    private async Task<Result> HandleSubscriptionDeleted(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        if (!verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId) ||
            string.IsNullOrEmpty(stripeSubId))
            return Result.Success();

        // ── Gap 6: direct lookup ──
        var subscription = await _subscriptionRepo.GetByStripeSubscriptionIdAsync(stripeSubId, ct);
        if (subscription == null || subscription.Status == SubscriptionStatus.Canceled)
            return Result.Success();

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.EndDate = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Subscription {SubscriptionId} canceled via Stripe webhook (Tenant: {TenantId})",
            subscription.Id, subscription.TenantId);

        return Result.Success();
    }

    /// <summary>
    /// customer.subscription.updated — Phase 5 will add full sync logic.
    /// </summary>
    private Task<Result> HandleSubscriptionUpdated(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        _logger.LogInformation(
            "customer.subscription.updated received (EventId: {EventId}) — full sync planned for Phase 5",
            verification.EventId);
        return Task.FromResult(Result.Success());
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
            Total = subscription.TotalAmount - subscription.PromotionDiscount,
            Status = status,
            BillingCycle = BillingCycleHelper.ToBillingCycle(subscription.Type),
            // Gap 8: set on checkout events too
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
            // Truncate to avoid DB column overflow
            GatewayResponse = rawJson?.Length > 2000 ? rawJson[..2000] : rawJson,
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(tx, ct);
    }
}
