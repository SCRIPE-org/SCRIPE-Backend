using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Handles incoming Stripe webhook events. This is the single source of truth
/// for subscription state — webhooks drive all state transitions.
/// 
/// Supported events:
/// - checkout.session.completed → Activate subscription, create Invoice (Paid)
/// - invoice.paid → Create Invoice for renewals
/// - invoice.payment_failed → Record failed payment, transition to PastDue
/// - customer.subscription.deleted → Cancel subscription
/// - customer.subscription.updated → Sync subscription dates
/// </summary>
public sealed class ProcessStripeWebhookCommandHandler : ICommandHandler<ProcessStripeWebhookCommand>
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ProcessStripeWebhookCommandHandler> _logger;

    public ProcessStripeWebhookCommandHandler(
        IPaymentGateway paymentGateway,
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IPaymentTransactionRepository transactionRepo,
        IUnitOfWork unitOfWork,
        ILogger<ProcessStripeWebhookCommandHandler> logger)
    {
        _paymentGateway = paymentGateway;
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _transactionRepo = transactionRepo;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result> Handle(
        ProcessStripeWebhookCommand request, CancellationToken ct)
    {
        // Step 1: Verify HMAC signature
        var verification = await _paymentGateway.VerifyWebhookAsync(
            request.Payload, request.SignatureHeader, ct);

        if (!verification.IsValid)
        {
            _logger.LogWarning("Webhook signature verification failed");
            return Result.Failure(new Error(
                "Webhook.InvalidSignature",
                "Invalid webhook signature",
                ErrorType.Validation));
        }

        _logger.LogInformation(
            "Processing Stripe webhook: {EventType} (EventId: {EventId})",
            verification.EventType, verification.EventId);

        // Step 2: Route to handler based on event type
        try
        {
            return verification.EventType switch
            {
                "checkout.session.completed" => await HandleCheckoutCompleted(verification, ct),
                "invoice.paid" => await HandleInvoicePaid(verification, ct),
                "invoice.payment_failed" => await HandlePaymentFailed(verification, ct),
                "customer.subscription.deleted" => await HandleSubscriptionDeleted(verification, ct),
                "customer.subscription.updated" => await HandleSubscriptionUpdated(verification, ct),
                _ => HandleUnknownEvent(verification)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error processing webhook event {EventType}: {Message}",
                verification.EventType, ex.Message);
            // Return success to Stripe anyway — we don't want retries for processing errors
            // The error is logged and can be investigated manually
            return Result.Success();
        }
    }

    /// <summary>
    /// checkout.session.completed: Tenant completed Stripe Checkout.
    /// Transition PendingPayment → Active. Create Invoice (Paid). Record transaction.
    /// </summary>
    private async Task<Result> HandleCheckoutCompleted(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        // Extract NEXORA metadata from the Stripe session
        if (!verification.Metadata.TryGetValue("nexora_subscription_id", out var subIdStr) ||
            !Guid.TryParse(subIdStr, out var subscriptionId))
        {
            _logger.LogWarning("checkout.session.completed missing nexora_subscription_id metadata");
            return Result.Success(); // Don't fail — might be a non-NEXORA checkout
        }

        var subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);
        if (subscription == null)
        {
            _logger.LogWarning("Subscription {SubscriptionId} not found for checkout completion", subscriptionId);
            return Result.Success();
        }

        // Store Stripe IDs on the subscription
        if (verification.Metadata.TryGetValue("stripe_customer_id", out var customerId))
            subscription.StripeCustomerId = customerId;
        if (verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId))
            subscription.StripeSubscriptionId = stripeSubId;

        // Transition to Active
        if (subscription.Status == SubscriptionStatus.PendingPayment)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.StartDate = DateTime.UtcNow;

            _logger.LogInformation(
                "Subscription {SubscriptionId} activated via checkout for Tenant {TenantId}",
                subscriptionId, subscription.TenantId);
        }

        // Create Invoice
        var invoice = await CreateInvoiceFromWebhook(
            subscription, verification, InvoiceStatus.Paid, ct);

        // Create Payment Transaction
        await CreateTransaction(
            invoice, subscription.TenantId, TransactionStatus.Succeeded, verification, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    /// <summary>
    /// invoice.paid: Recurring payment succeeded (renewal).
    /// Create Invoice (Paid). Record transaction.
    /// </summary>
    private async Task<Result> HandleInvoicePaid(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id")
            ?? verification.EventId; // Fallback to event ID for dedup

        // Idempotency: check if we already processed this invoice
        var existingInvoice = await _invoiceRepo.GetByStripeInvoiceIdAsync(stripeInvoiceId, ct);
        if (existingInvoice != null)
        {
            _logger.LogInformation("Invoice {StripeInvoiceId} already processed, skipping", stripeInvoiceId);
            return Result.Success();
        }

        // Find subscription
        TenantSubscription? subscription = null;
        if (verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId) &&
            !string.IsNullOrEmpty(stripeSubId))
        {
            var allSubs = await _subscriptionRepo.GetAllActiveAsync(ct);
            subscription = allSubs.FirstOrDefault(s => s.StripeSubscriptionId == stripeSubId);
        }

        if (subscription == null)
        {
            _logger.LogWarning("No subscription found for invoice.paid event");
            return Result.Success();
        }

        // Create Invoice
        var invoice = await CreateInvoiceFromWebhook(
            subscription, verification, InvoiceStatus.Paid, ct);
        invoice.StripeInvoiceId = stripeInvoiceId;
        invoice.PaidAt = DateTime.UtcNow;

        // Create Transaction
        await CreateTransaction(
            invoice, subscription.TenantId, TransactionStatus.Succeeded, verification, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    /// <summary>
    /// invoice.payment_failed: Recurring payment failed.
    /// Create Invoice (Pending). Record failed transaction. Transition to PastDue.
    /// </summary>
    private async Task<Result> HandlePaymentFailed(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        TenantSubscription? subscription = null;
        if (verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId) &&
            !string.IsNullOrEmpty(stripeSubId))
        {
            var allSubs = await _subscriptionRepo.GetAllActiveAsync(ct);
            subscription = allSubs.FirstOrDefault(s => s.StripeSubscriptionId == stripeSubId);
        }

        if (subscription != null)
        {
            // Create Invoice in Pending state
            var invoice = await CreateInvoiceFromWebhook(
                subscription, verification, InvoiceStatus.Pending, ct);

            // Record failed transaction
            var failureReason = verification.Metadata.GetValueOrDefault("failure_reason")
                ?? "Payment failed";
            await CreateTransaction(
                invoice, subscription.TenantId, TransactionStatus.Failed, verification, ct,
                failureReason);

            // Transition to PastDue (Phase 5 adds grace period + dunning)
            if (subscription.Status == SubscriptionStatus.Active)
            {
                subscription.Status = SubscriptionStatus.PastDue;
                subscription.GracePeriodEndsAt = DateTime.UtcNow.AddDays(7); // 7-day grace

                _logger.LogWarning(
                    "Subscription {SubscriptionId} transitioned to PastDue for Tenant {TenantId}",
                    subscription.Id, subscription.TenantId);
            }

            await _unitOfWork.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    /// <summary>
    /// customer.subscription.deleted: Stripe subscription was canceled.
    /// Transition to Canceled.
    /// </summary>
    private async Task<Result> HandleSubscriptionDeleted(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        if (verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId) &&
            !string.IsNullOrEmpty(stripeSubId))
        {
            var allSubs = await _subscriptionRepo.GetAllActiveAsync(ct);
            var subscription = allSubs.FirstOrDefault(s => s.StripeSubscriptionId == stripeSubId);

            if (subscription != null &&
                subscription.Status != SubscriptionStatus.Canceled)
            {
                subscription.Status = SubscriptionStatus.Canceled;
                subscription.EndDate = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync(ct);

                _logger.LogInformation(
                    "Subscription {SubscriptionId} canceled via Stripe webhook for Tenant {TenantId}",
                    subscription.Id, subscription.TenantId);
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// customer.subscription.updated: Stripe subscription was modified.
    /// Sync dates and status.
    /// </summary>
    private async Task<Result> HandleSubscriptionUpdated(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        // For now, log the event. Full sync logic comes in Phase 5.
        _logger.LogInformation(
            "Received customer.subscription.updated webhook (EventId: {EventId}). " +
            "Full sync will be implemented in Phase 5.",
            verification.EventId);

        return Result.Success();
    }

    /// <summary>Logs unhandled event types (not an error — Stripe sends many events).</summary>
    private Result HandleUnknownEvent(WebhookVerificationResult verification)
    {
        _logger.LogDebug(
            "Ignoring unhandled Stripe event type: {EventType}",
            verification.EventType);
        return Result.Success();
    }

    // ── Private Helpers ──

    private async Task<Invoice> CreateInvoiceFromWebhook(
        TenantSubscription subscription,
        WebhookVerificationResult verification,
        InvoiceStatus status,
        CancellationToken ct)
    {
        var sequenceNumber = await _invoiceRepo.GetNextSequenceNumberAsync(ct);
        var invoiceNumber = $"INV-{DateTime.UtcNow:yyyy}-{sequenceNumber:D5}";

        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            TenantId = subscription.TenantId,
            SubscriptionId = subscription.Id,
            InvoiceNumber = invoiceNumber,
            Currency = subscription.Currency,
            SubTotal = subscription.TotalAmount,
            DiscountAmount = subscription.PromotionDiscount,
            TaxAmount = 0,
            Total = subscription.TotalAmount,
            Status = status,
            BillingCycle = BillingCycleHelper.ToBillingCycle(subscription.Type),
            PaidAt = status == InvoiceStatus.Paid ? DateTime.UtcNow : null,
            LineItems = new List<InvoiceLineItem>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    Description = $"{subscription.Edition?.Name ?? "Subscription"} - {subscription.Type}",
                    Quantity = 1,
                    UnitPrice = subscription.TotalAmount,
                    Total = subscription.TotalAmount,
                }
            }
        };

        await _invoiceRepo.AddAsync(invoice, ct);
        return invoice;
    }

    private async Task CreateTransaction(
        Invoice invoice,
        Guid tenantId,
        TransactionStatus status,
        WebhookVerificationResult verification,
        CancellationToken ct,
        string? failureReason = null)
    {
        var transaction = new PaymentTransaction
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
            GatewayResponse = verification.RawJson?.Length > 2000
                ? verification.RawJson[..2000]
                : verification.RawJson,
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(transaction, ct);
    }
}
