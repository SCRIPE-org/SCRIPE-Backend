using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Messaging;
using Core.Application.Settings;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;

using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

// For UserSubscription activation on payment_intent.succeeded (Connect destination charges)

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Handles incoming Stripe webhook events. Single source of truth for subscription state.
///
/// Supported events:
/// - checkout.session.completed      → Activate subscription, create Invoice (Paid), GRANT permissions
/// - invoice.paid                    → Create Invoice for renewals (idempotent)
/// - invoice.payment_failed          → Record failed payment, transition to PastDue, send dunning email
/// - customer.subscription.deleted   → Cancel subscription, REVOKE permissions
/// - customer.subscription.updated   → Sync status from Stripe
/// - charge.refunded                 → Record refund transaction
/// - payment_intent.succeeded        → Log successful payment confirmation
/// </summary>
public sealed class ProcessStripeWebhookCommandHandler : ICommandHandler<ProcessStripeWebhookCommand>
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IUserSubscriptionRepository _userSubRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;
    private readonly IFeatureCache _featureCache;
    private readonly IEmailSender _emailSender;
    private readonly ITenantAdminEmailResolver _contactResolver;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IDunningNotificationRepository _dunningRepo;
    private readonly IIdEncryptionService _enc;
    private readonly BrandingSettings _branding;
    private readonly ILogger<ProcessStripeWebhookCommandHandler> _logger;

    public ProcessStripeWebhookCommandHandler(
        IPaymentGateway paymentGateway,
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IPaymentTransactionRepository transactionRepo,
        IEditionRepository editionRepo,
        IUserSubscriptionRepository userSubRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        IFeatureCache featureCache,
        IEmailSender emailSender,
        ITenantAdminEmailResolver contactResolver,
        ITenantInfoResolver tenantInfoResolver,
        ITenantUrlResolver urlResolver,
        IDunningNotificationRepository dunningRepo,
        IIdEncryptionService enc,
        IOptions<BrandingSettings> branding,
        ILogger<ProcessStripeWebhookCommandHandler> logger)
    {
        _paymentGateway = paymentGateway;
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _transactionRepo = transactionRepo;
        _editionRepo = editionRepo;
        _userSubRepo = userSubRepo;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _featureCache = featureCache;
        _emailSender = emailSender;
        _contactResolver = contactResolver;
        _tenantInfoResolver = tenantInfoResolver;
        _urlResolver = urlResolver;
        _dunningRepo = dunningRepo;
        _enc = enc;
        _branding = branding.Value;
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
                "checkout.session.completed"      => await HandleCheckoutCompleted(verification, ct),
                "invoice.paid"                    => await HandleInvoicePaid(verification, ct),
                "invoice.payment_failed"          => await HandlePaymentFailed(verification, ct),
                "customer.subscription.deleted"   => await HandleSubscriptionDeleted(verification, ct),
                "customer.subscription.updated"   => await HandleSubscriptionUpdated(verification, ct),
                "charge.refunded"                 => await HandleChargeRefunded(verification, ct),
                "payment_intent.succeeded"        => await HandlePaymentIntentSucceeded(verification, ct),
                _                                 => HandleUnknownEvent(verification)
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

        var subscriptionKey = StripeMetadataKeys.SubscriptionId(_branding.MetricsPrefix);
        if (!verification.Metadata.TryGetValue(subscriptionKey, out var subIdStr) ||
            !Guid.TryParse(subIdStr, out var subscriptionId))
        {
            _logger.LogWarning(
                "checkout.session.completed missing {MetadataKey} metadata (EventId: {EventId})",
                subscriptionKey, verification.EventId);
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

        // ── Dunning Stage 1: Send immediate "Payment Failed" email ──
        await SendPaymentFailedEmailAsync(subscription, failureReason, ct);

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
    /// customer.subscription.updated — Syncs Stripe status changes to local subscription.
    /// Handles: past_due, unpaid, active (recovery), canceling (end-of-period).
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

    /// <summary>
    /// charge.refunded — Stripe processed a full or partial refund.
    /// Records the refund as a PaymentTransaction for audit trail.
    /// </summary>
    private async Task<Result> HandleChargeRefunded(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        // Idempotency guard
        var existingTx = await _transactionRepo.GetByGatewayTransactionIdAsync(verification.EventId, ct);
        if (existingTx != null)
        {
            _logger.LogInformation(
                "Duplicate charge.refunded event skipped (EventId: {EventId})",
                verification.EventId);
            return Result.Success();
        }

        // Try to find the subscription via Stripe subscription or customer ID
        TenantSubscription? subscription = null;
        if (verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId) &&
            !string.IsNullOrEmpty(stripeSubId))
        {
            subscription = await _subscriptionRepo.GetByStripeSubscriptionIdAsync(stripeSubId, ct);
        }

        // Parse refund amount from metadata or raw JSON
        var refundAmount = 0m;
        if (verification.Metadata.TryGetValue("amount_refunded", out var amountStr) &&
            decimal.TryParse(amountStr, out var parsedAmount))
        {
            refundAmount = parsedAmount;
        }
        else
        {
            // Try parsing from raw JSON
            try
            {
                using var jsonDoc = System.Text.Json.JsonDocument.Parse(verification.RawJson);
                var root = jsonDoc.RootElement;
                if (root.TryGetProperty("data", out var data) &&
                    data.TryGetProperty("object", out var obj) &&
                    obj.TryGetProperty("amount_refunded", out var amountProp))
                {
                    // Stripe amounts are in cents
                    refundAmount = amountProp.GetInt64() / 100m;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "charge.refunded: could not parse refund amount from raw JSON");
            }
        }

        // Record the refund transaction
        var tenantId = subscription?.TenantId ?? Guid.Empty;
        var rawJson = verification.RawJson;
        var currencyStr = verification.Metadata.GetValueOrDefault("currency") ?? "usd";
        _ = Enum.TryParse<Currency>(currencyStr, ignoreCase: true, out var parsedCurrency);
        if (parsedCurrency == 0) parsedCurrency = Currency.USD;

        var tx = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            InvoiceId = null, // Refunds may not map to a specific invoice
            TenantId = tenantId,
            Gateway = PaymentGatewayType.Stripe,
            GatewayTransactionId = verification.EventId,
            GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id"),
            Amount = -refundAmount, // Negative to indicate refund
            Currency = parsedCurrency,
            Status = TransactionStatus.Refunded,
            FailureReason = null,
            GatewayResponse = rawJson?.Length > 3900 ? rawJson[..3900] : rawJson,
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(tx, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "charge.refunded processed: {Amount} refunded (Tenant: {TenantId}, EventId: {EventId})",
            refundAmount, tenantId, verification.EventId);

        return Result.Success();
    }

    /// <summary>
    /// payment_intent.succeeded — Stripe confirmed payment intent.
    /// Records the transaction for audit AND activates any PendingPayment
    /// UserSubscription linked via nexora_user_sub_id metadata.
    ///
    /// IMPORTANT: With Stripe Connect destination charges, payment_intent.succeeded
    /// fires on the PLATFORM account (here), NOT on the connected account.
    /// So UserSubscription activation MUST happen in this handler.
    /// </summary>
    private async Task<Result> HandlePaymentIntentSucceeded(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        // Idempotency guard
        var existingTx = await _transactionRepo.GetByGatewayTransactionIdAsync(verification.EventId, ct);
        if (existingTx != null)
        {
            _logger.LogInformation(
                "Duplicate payment_intent.succeeded event skipped (EventId: {EventId})",
                verification.EventId);
            return Result.Success();
        }

        // Parse amount and payment intent ID from raw JSON
        var amount = 0m;
        var parsedPiCurrency = Currency.USD;
        var paymentIntentId = "";
        try
        {
            using var jsonDoc = System.Text.Json.JsonDocument.Parse(verification.RawJson);
            var root = jsonDoc.RootElement;
            if (root.TryGetProperty("data", out var data) &&
                data.TryGetProperty("object", out var obj))
            {
                if (obj.TryGetProperty("amount_received", out var amountProp))
                    amount = amountProp.GetInt64() / 100m;
                if (obj.TryGetProperty("currency", out var currProp))
                {
                    var currStr = currProp.GetString() ?? "usd";
                    if (Enum.TryParse<Currency>(currStr, ignoreCase: true, out var parsed) && parsed != 0)
                        parsedPiCurrency = parsed;
                }
                if (obj.TryGetProperty("id", out var idProp))
                    paymentIntentId = idProp.GetString() ?? "";
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "payment_intent.succeeded: could not parse amount from raw JSON");
        }

        // Record for audit trail
        var rawJson = verification.RawJson;
        var tx = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            InvoiceId = null,
            TenantId = Guid.Empty,
            Gateway = PaymentGatewayType.Stripe,
            GatewayTransactionId = verification.EventId,
            GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id"),
            Amount = amount,
            Currency = parsedPiCurrency,
            Status = TransactionStatus.Succeeded,
            GatewayResponse = rawJson?.Length > 3900 ? rawJson[..3900] : rawJson,
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(tx, ct);

        // ── Activate UserSubscription via nexora_user_sub_id metadata ────────
        // This handles the Stripe Connect self-service checkout flow:
        //   Simulator → self-subscribe (PendingPayment) → Stripe Checkout → payment_intent.succeeded
        // The nexora_user_sub_id is an AES-encrypted Guid set by the simulator in Stripe metadata.
        const string userSubKey = "nexora_user_sub_id";
        if (verification.Metadata.TryGetValue(userSubKey, out var userSubIdStr) &&
            !string.IsNullOrWhiteSpace(userSubIdStr))
        {
            var userSubId = _enc.TryDecrypt(userSubIdStr) ?? Guid.Empty;

            // Fallback: try raw Guid parse (for dev/test with unencrypted IDs)
            if (userSubId == Guid.Empty && !Guid.TryParse(userSubIdStr, out userSubId))
            {
                _logger.LogWarning(
                    "Failed to decrypt/parse nexora_user_sub_id '{EncryptedValue}' — skipping activation",
                    userSubIdStr);
                userSubId = Guid.Empty;
            }

            if (userSubId != Guid.Empty)
            {
                var userSub = await _userSubRepo.GetByIdAsync(userSubId, ct);
                if (userSub != null && userSub.Status == UserSubscriptionStatus.PendingPayment)
                {
                    userSub.Status = UserSubscriptionStatus.Active;
                    userSub.PaymentMethod = "stripe_connect";
                    userSub.ExternalPaymentId = !string.IsNullOrEmpty(paymentIntentId)
                        ? paymentIntentId : verification.EventId;
                    userSub.StartedAt = DateTime.UtcNow;

                    var billingCycle = verification.Metadata.GetValueOrDefault("nexoraBillingCycle", "Monthly");
                    userSub.ExpiresAt = billingCycle.ToLowerInvariant() switch
                    {
                        "monthly" => DateTime.UtcNow.AddMonths(1),
                        "yearly" => DateTime.UtcNow.AddYears(1),
                        "lifetime" => null,
                        _ => DateTime.UtcNow.AddMonths(1),
                    };

                    _userSubRepo.Update(userSub);

                    _logger.LogInformation(
                        "UserSubscription {Id} activated for User {UserId} — PI: {PaymentIntentId}, Cycle: {BillingCycle}",
                        userSub.Id, userSub.UserId, paymentIntentId, billingCycle);

                    // ── Publish event to trigger confirmation email with PDF receipt ──
                    await _publisher.Publish(
                        new DomainEventNotification<UserSubscriptionActivatedByPaymentEvent>(
                            new UserSubscriptionActivatedByPaymentEvent(
                                UserSubscriptionId: userSub.Id,
                                UserId: userSub.UserId,
                                TenantId: userSub.TenantId,
                                TenantPlanId: userSub.TenantPlanId,
                                PaymentIntentId: paymentIntentId,
                                AmountPaid: amount,
                                Currency: parsedPiCurrency.ToString(),
                                BillingCycle: billingCycle
                            )
                        ), ct);
                }
                else
                {
                    _logger.LogWarning(
                        "UserSubscription {Id} not found or not in PendingPayment status — skipping activation",
                        userSubId);
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "payment_intent.succeeded recorded: {Amount} {Currency} (EventId: {EventId})",
            amount, parsedPiCurrency, verification.EventId);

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
            // Truncate to 3900 chars to stay safely under Oracle's 4000-byte VARCHAR2 limit
            GatewayResponse = rawJson?.Length > 3900 ? rawJson[..3900] : rawJson,
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(tx, ct);
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  Dunning Email (Stage 1: Immediate Payment Failure)
    // ────────────────────────────────────────────────────────────────────────────

    private async Task SendPaymentFailedEmailAsync(
        TenantSubscription subscription, string failureReason, CancellationToken ct)
    {
        try
        {
            // Deduplicate: check if we already sent this stage for this subscription
            var alreadySent = await _dunningRepo.ExistsAsync(subscription.Id, "PaymentFailed", ct);
            if (alreadySent) return;

            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(subscription.TenantId, ct);
            if (tenantInfo == null) return;

            var contact = await _contactResolver.ResolveAsync(subscription.TenantId, ct);
            if (contact == null || string.IsNullOrWhiteSpace(contact.Email)) return;

            var adminName = contact.DisplayName;

            var editionName = subscription.Edition?.DisplayNameEn ?? subscription.Edition?.Name ?? "Your Plan";
            var billingUrl = await _urlResolver.GetTenantUrlAsync(
                subscription.TenantId, tenantInfo.Code, "entitlements/billing-dashboard", ct);

            var graceDays = subscription.GracePeriodEndsAt.HasValue
                ? (int)Math.Ceiling((subscription.GracePeriodEndsAt.Value - DateTime.UtcNow).TotalDays)
                : 7;

            var subject = $"⚠️ Payment Failed — Action Required for {editionName}";
            var body = BuildPaymentFailedEmailBody(
                adminName, tenantInfo.Name, editionName, failureReason, graceDays, billingUrl);

            await _emailSender.SendEmailAsync(contact.Email, subject, body, ct);

            // Track notification to prevent duplicate sends on Stripe retries
            await _dunningRepo.AddAsync(new DunningNotification
            {
                Id = Guid.NewGuid(),
                SubscriptionId = subscription.Id,
                TenantId = subscription.TenantId,
                Stage = "PaymentFailed",
                SentAt = DateTime.UtcNow,
                SentToEmail = contact.Email
            }, ct);

            _logger.LogInformation(
                "Sent PaymentFailed dunning email to {Email} for Subscription {SubId} (Tenant: {TenantName})",
                contact.Email, subscription.Id, tenantInfo.Name);
        }
        catch (Exception ex)
        {
            // Email failure must NOT break the webhook response
            _logger.LogWarning(ex,
                "Failed to send payment-failed dunning email for Subscription {SubId}",
                subscription.Id);
        }
    }

    private static string BuildPaymentFailedEmailBody(
        string adminName, string tenantName, string editionName,
        string failureReason, int graceDays, string billingUrl)
    {
        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif; background: #0f172a; padding: 0; margin: 0; -webkit-font-smoothing: antialiased;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">

                <!-- Header -->
                <div style="background: linear-gradient(135deg, #f59e0b 0%, #d97706 50%, #b45309 100%); border-radius: 16px 16px 0 0; padding: 40px 32px; text-align: center;">
                  <div style="display: inline-block; background: rgba(255,255,255,0.18); border-radius: 50%; width: 64px; height: 64px; line-height: 64px; margin: 0 0 16px; font-size: 28px;">
                    💳
                  </div>
                  <h1 style="color: #ffffff; font-size: 24px; font-weight: 700; margin: 0 0 6px;">Payment Failed</h1>
                  <p style="color: rgba(255,255,255,0.85); font-size: 14px; margin: 0;">We couldn't process your subscription payment</p>
                </div>

                <!-- Body -->
                <div style="background: #ffffff; padding: 36px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 24px;">
                    Hi <strong>{{adminName}}</strong>,<br/><br/>
                    We attempted to charge your payment method for the <strong style="color: #d97706;">{{editionName}}</strong>
                    subscription for <strong>{{tenantName}}</strong>, but the payment was declined.
                  </p>

                  <!-- Failure reason -->
                  <div style="background: #fef3c7; border: 1px solid #fde68a; border-left: 4px solid #f59e0b; border-radius: 8px; padding: 16px 20px; margin: 0 0 24px;">
                    <p style="color: #92400e; font-size: 13px; margin: 0 0 4px; font-weight: 600;">Reason</p>
                    <p style="color: #78350f; font-size: 14px; margin: 0;">{{failureReason}}</p>
                  </div>

                  <!-- Grace period info -->
                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 8px; padding: 20px; margin: 0 0 24px;">
                    <h3 style="color: #374151; font-size: 14px; font-weight: 600; margin: 0 0 12px;">What happens next?</h3>
                    <ul style="color: #6b7280; font-size: 13px; line-height: 2; margin: 0; padding: 0 0 0 20px;">
                      <li>Your account remains <strong>fully active</strong> for the next <strong>{{graceDays}} day(s)</strong></li>
                      <li>We'll automatically retry the payment</li>
                      <li>If payment fails after the grace period, your account may be downgraded</li>
                    </ul>
                  </div>

                  <!-- CTA -->
                  <div style="text-align: center; margin: 0 0 24px;">
                    <a href="{{billingUrl}}" style="display: inline-block; background: linear-gradient(135deg, #6366f1, #4f46e5); color: #ffffff; text-decoration: none; padding: 14px 36px; border-radius: 10px; font-size: 15px; font-weight: 600; box-shadow: 0 4px 14px rgba(99, 102, 241, 0.4);">
                      Update Payment Method →
                    </a>
                  </div>

                  <p style="color: #6b7280; font-size: 13px; line-height: 1.6; margin: 0;">
                    If you believe this is an error, please check with your bank or contact our support team.
                  </p>
                </div>

                <!-- Footer -->
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 20px 32px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">
                    © {{DateTime.UtcNow.Year}} NEXORA. All rights reserved.
                  </p>
                </div>

              </div>
            </body>
            </html>
            """;
    }
}
