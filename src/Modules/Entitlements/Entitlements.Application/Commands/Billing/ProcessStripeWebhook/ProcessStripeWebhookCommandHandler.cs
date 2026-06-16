using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;
using System.Globalization;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Events;
using AstraFlow.Mediator;
using Core.Application.Settings;
using static Core.Application.Emails.ScripeEmailTheme;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook;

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
public sealed class ProcessStripeWebhookCommandHandler : IRequestHandler<ProcessStripeWebhookCommand, Result>
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IEditionPriceRepository _editionPriceRepo;
    private readonly IUserSubscriptionRepository _userSubRepo;
    private readonly IPendingSignupSessionRepository _pendingSignupSessionRepo;
    private readonly IStripeEventLogRepository _stripeEventLogRepo;
    private readonly ITenantProvisioner _tenantProvisioner;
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
        IEditionPriceRepository editionPriceRepo,
        IUserSubscriptionRepository userSubRepo,
        IPendingSignupSessionRepository pendingSignupSessionRepo,
        IStripeEventLogRepository stripeEventLogRepo,
        ITenantProvisioner tenantProvisioner,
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
        _editionPriceRepo = editionPriceRepo;
        _userSubRepo = userSubRepo;
        _pendingSignupSessionRepo = pendingSignupSessionRepo;
        _stripeEventLogRepo = stripeEventLogRepo;
        _tenantProvisioner = tenantProvisioner;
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
        var verification = await _paymentGateway.VerifyWebhookAsync(
            request.Payload, request.SignatureHeader, ct);

        if (!verification.IsValid)
        {
            _logger.LogWarning("Stripe webhook signature verification failed");
            return Result.Failure(Error.Validation(
                "Webhook.InvalidSignature",
                "Invalid webhook signature"));
        }

        var eventRegistration = await TryRegisterStripeEventAsync(verification, ct);
        if (eventRegistration.Status == StripeEventRegistrationStatus.DuplicateTerminal)
            return Result.Success();

        if (eventRegistration.Status == StripeEventRegistrationStatus.AlreadyProcessing)
            return Error.Problem(
                "Webhook.EventAlreadyProcessing",
                "Stripe event is already being processed; retry later.");

        var eventLog = eventRegistration.EventLog!;

        _logger.LogInformation(
            "Stripe webhook received: {EventType} (EventId: {EventId})",
            verification.EventType, verification.EventId);

        try
        {
            var result = verification.EventType switch
            {
                "checkout.session.completed" => await HandleCheckoutCompleted(verification, ct),
                "checkout.session.async_payment_succeeded" => await HandleCheckoutCompleted(verification, ct),
                "checkout.session.async_payment_failed" => await HandleCheckoutAsyncPaymentFailed(verification, ct),
                "checkout.session.expired" => await HandleCheckoutExpired(verification, ct),
                "invoice.paid" => await HandleInvoicePaid(verification, ct),
                "invoice.payment_failed" => await HandlePaymentFailed(verification, ct),
                "customer.subscription.deleted" => await HandleSubscriptionDeleted(verification, ct),
                "customer.subscription.updated" => await HandleSubscriptionUpdated(verification, ct),
                "customer.subscription.trial_will_end" => await HandleTrialWillEnd(verification, ct),
                "charge.refunded" => await HandleChargeRefunded(verification, ct),
                "payment_intent.succeeded" => await HandlePaymentIntentSucceeded(verification, ct),
                _ => HandleUnknownEvent(verification)
            };

            eventLog.Status = ResolveEventStatus(verification.EventType, result);
            eventLog.ErrorMessage = result.IsFailure ? SanitizeFailure(result.Error.Message) : null;
            eventLog.ProcessedAt = DateTime.UtcNow;
            _stripeEventLogRepo.Update(eventLog);
            await _unitOfWork.SaveChangesAsync(ct);

            return result;
        }
        catch (Exception ex)
        {
            eventLog.Status = "Failed";
            eventLog.ErrorMessage = SanitizeFailure(ex.Message);
            eventLog.ProcessedAt = DateTime.UtcNow;
            _stripeEventLogRepo.Update(eventLog);
            try { await _unitOfWork.SaveChangesAsync(ct); }
            catch (Exception saveEx)
            {
                _logger.LogError(saveEx,
                    "Failed to persist Stripe event failure state for {EventId}",
                    verification.EventId);
            }

            _logger.LogError(ex,
                "Unhandled error processing Stripe webhook {EventType} (EventId: {EventId}): {Message}",
                verification.EventType, verification.EventId, ex.Message);
            return Result.Failure(Error.Problem(
                "Webhook.ProcessingFailed",
                "Stripe webhook processing failed; retry is required."));
        }
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  Event Handlers
    // ────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// checkout.session.completed
    /// Tenant completed Stripe Checkout. Activate subscription, create first Invoice.
    /// GAP-B fix: Fire SubscriptionChangedEvent to GRANT permissions.
    /// Signup path: if signup_ref is in metadata, fire SignupCheckoutCompletedEvent
    ///              for Identity to activate the SignupSession (§3.7 / G23).
    /// </summary>
    private async Task<Result> HandleCheckoutCompleted(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        if (IsDirectSignupCheckout(verification))
            return await HandleDirectSignupCheckoutCompleted(verification, ct);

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

        var incomingSessionId = verification.Metadata.GetValueOrDefault("stripe_checkout_session_id");
        var stripeSubIdStr = verification.Metadata.GetValueOrDefault("stripe_subscription_id");

        // ── R3 stale-session guard ──
        // Only the checkout session we are currently expecting may activate the subscription.
        // A completed session that does not match (user paid an old session after change-plan/resume)
        // is a stray: cancel its gateway subscription immediately so no orphan billing exists.
        var isSelfServiceSignup = !string.IsNullOrEmpty(subscription.GatewayCheckoutSessionId);
        if (isSelfServiceSignup &&
            !string.IsNullOrEmpty(incomingSessionId) &&
            !string.Equals(subscription.GatewayCheckoutSessionId, incomingSessionId, StringComparison.Ordinal))
        {
            _logger.LogCritical(
                "STALE checkout session {IncomingSessionId} completed for Subscription {SubscriptionId} " +
                "(expected {ExpectedSessionId}). Canceling stray gateway subscription {StripeSubId}. " +
                "OPS: verify the customer was refunded for the stray payment.",
                incomingSessionId, subscription.Id, subscription.GatewayCheckoutSessionId, stripeSubIdStr);

            if (!string.IsNullOrEmpty(stripeSubIdStr))
            {
                try { await _paymentGateway.CancelSubscriptionAsync(stripeSubIdStr, immediately: true, ct); }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Failed to cancel stray Stripe subscription {StripeSubId} — cancel manually in the Dashboard.",
                        stripeSubIdStr);
                }
            }
            return Result.Success();
        }

        // Update Stripe customer/subscription IDs
        if (verification.Metadata.TryGetValue("stripe_customer_id", out var customerId))
            subscription.GatewayCustomerId = customerId;
        if (!string.IsNullOrEmpty(stripeSubIdStr))
            subscription.GatewaySubscriptionId = stripeSubIdStr;

        // ── Trial detection: read the Stripe subscription back (authoritative) ──
        // Self-service trials are created with subscription_data.trial_period_days —
        // the Stripe subscription starts "trialing" and the first invoice is $0.
        var isTrialing = false;
        DateTime? trialEndsAt = null;
        if (!string.IsNullOrEmpty(stripeSubIdStr))
        {
            try
            {
                var gatewaySub = await _paymentGateway.GetSubscriptionAsync(stripeSubIdStr, ct);
                if (gatewaySub != null &&
                    string.Equals(gatewaySub.Status, "trialing", StringComparison.OrdinalIgnoreCase))
                {
                    isTrialing = true;
                    trialEndsAt = gatewaySub.TrialEnd;
                }
            }
            catch (NotSupportedException) { /* non-Stripe gateway — no trial read-back */ }
        }

        // ── GAP-B: Activate + grant permissions if still pending ──
        var wasActivated = false;
        if (subscription.Status == SubscriptionStatus.PendingPayment)
        {
            subscription.Status = isTrialing ? SubscriptionStatus.Trialing : SubscriptionStatus.Active;
            subscription.IsActive = true; // M-03 fix: Ensure IsActive is set
            subscription.StartDate = DateTime.UtcNow;
            if (isTrialing)
                subscription.TrialEndsAt = trialEndsAt;
            subscription.GatewayCheckoutSessionId = null; // correlation key is spent
            wasActivated = true;
            _logger.LogInformation(
                "Subscription {SubscriptionId} activated ({Status}) for Tenant {TenantId}",
                subscription.Id, subscription.Status, subscription.TenantId);
        }

        // ── Discount audit (promo applied on the Stripe page) ──
        if (verification.Metadata.TryGetValue("amount_discount", out var discountStr) &&
            decimal.TryParse(discountStr, out var discountAmount) && discountAmount > 0)
        {
            subscription.PromotionDiscount = discountAmount;
        }

        // ── Invoice policy (R6/R7): invoice.paid is the SOLE invoice-creation path for
        // subscription-mode checkouts — Stripe always issues an invoice for them ($0 for
        // trial starts), and only invoice.paid carries the Stripe-actual amount.
        // Payment-mode (lifetime) keeps creating the local invoice here.
        var sessionMode = verification.Metadata.GetValueOrDefault("stripe_session_mode") ?? "subscription";
        if (!string.Equals(sessionMode, "subscription", StringComparison.OrdinalIgnoreCase))
        {
            var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");
            var invoice = await CreateInvoiceAsync(subscription, InvoiceStatus.Paid, stripeInvoiceId, ct);
            invoice.PaidAt = DateTime.UtcNow;

            await CreateTransactionAsync(invoice, subscription.TenantId,
                TransactionStatus.Succeeded, verification, ct);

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
        }
        else
        {
            // Still record the event for idempotency (the dedup check at the top keys on EventId)
            await CreateStandaloneTransactionAsync(subscription.TenantId,
                TransactionStatus.Succeeded, verification, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        // ── GAP-B: Fire SubscriptionChangedEvent to GRANT permissions ──
        if (wasActivated)
        {
            _featureCache.InvalidateTenant(subscription.TenantId);
            await PublishSubscriptionChangedAsync(
                subscription, isTrialing ? "Trialing" : "Active", ct);
        }

        // ── Self-service signup: notify Identity to flip the SignupSession (R9-compliant) ──
        // Correlation key is the checkout session ID — the signupRef never touched Stripe.
        // Identity matches SignupSession.ActiveCheckoutSessionId and sets Status=Active;
        // the finalize page then consumes the ref via POST /signup/complete-session.
        if (wasActivated && isSelfServiceSignup && !string.IsNullOrEmpty(incomingSessionId))
        {
            await _publisher.Publish(
                new Core.Domain.Events.SignupCheckoutCompletedEvent(
                    TenantId: subscription.TenantId,
                    CheckoutSessionId: incomingSessionId,
                    StripeSubscriptionId: stripeSubIdStr,
                    StripeCustomerId: verification.Metadata.GetValueOrDefault("stripe_customer_id"),
                    IsTrialing: isTrialing,
                    TrialEndsAt: trialEndsAt
                ),
                ct
            );
        }

        return Result.Success();
    }


    /// <summary>
    /// checkout.session.expired — A hosted checkout session timed out (24h Stripe TTL)
    /// or was explicitly expired (abandon / change-plan / resume).
    /// Self-service signups: notify Identity so the SignupSession flips to Failed and the
    /// finalize page can show "Your card was not charged." The pending tenant is reclaimed
    /// by the reaper job, not here.
    /// </summary>
    private async Task<Result> HandleCheckoutExpired(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        var expiredSessionId = verification.Metadata.GetValueOrDefault("stripe_checkout_session_id");
        if (string.IsNullOrEmpty(expiredSessionId))
            return Result.Success();

        if (TryGetPendingSignupSessionId(verification, out var pendingSessionId))
        {
            var pendingSession = await _pendingSignupSessionRepo.GetByIdAsync(pendingSessionId, ct);
            if (pendingSession != null &&
                !string.Equals(pendingSession.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                pendingSession.Status = "Expired";
                pendingSession.Notes = "Stripe checkout session expired before payment completion.";
                _pendingSignupSessionRepo.Update(pendingSession);
                await _unitOfWork.SaveChangesAsync(ct);
            }

            _logger.LogInformation(
                "Direct signup checkout expired. PendingSessionId={PendingSessionId}, StripeSessionId={StripeSessionId}",
                pendingSessionId, expiredSessionId);

            return Result.Success();
        }

        // Clear the expectation on the local subscription if it still points at this session
        var subscriptionKey = StripeMetadataKeys.SubscriptionId(_branding.MetricsPrefix);
        if (verification.Metadata.TryGetValue(subscriptionKey, out var subIdStr) &&
            Guid.TryParse(subIdStr, out var subscriptionId))
        {
            var subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);
            if (subscription != null &&
                subscription.Status == SubscriptionStatus.PendingPayment &&
                string.Equals(subscription.GatewayCheckoutSessionId, expiredSessionId, StringComparison.Ordinal))
            {
                subscription.GatewayCheckoutSessionId = null;
                await _unitOfWork.SaveChangesAsync(ct);
            }
        }

        await _publisher.Publish(
            new Core.Domain.Events.SignupCheckoutExpiredEvent(expiredSessionId), ct);

        _logger.LogInformation(
            "checkout.session.expired processed for session {SessionId}", expiredSessionId);

        return Result.Success();
    }

    /// <summary>
    /// customer.subscription.trial_will_end — fires ~3 days before a trial converts to paid.
    /// Sends OUR reminder email: the exact price, the exact charge date, and a billing link
    /// so canceling stays ≤2 clicks (R18/U3). Stripe's own emails are disabled in the Dashboard.
    /// </summary>
    private async Task<Result> HandleTrialWillEnd(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        if (!verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId) ||
            string.IsNullOrEmpty(stripeSubId))
            return Result.Success();

        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
        if (subscription == null)
        {
            _logger.LogWarning(
                "trial_will_end: no local subscription for Stripe sub {StripeSubId}", stripeSubId);
            return Result.Success();
        }

        // Dedup: one reminder per subscription (Stripe retries + repeated events)
        var alreadySent = await _dunningRepo.ExistsAsync(subscription.Id, "TrialWillEnd", ct);
        if (alreadySent)
            return Result.Success();

        try
        {
            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(subscription.TenantId, ct);
            var contact = await _contactResolver.ResolveAsync(subscription.TenantId, ct);
            if (tenantInfo == null || contact == null || string.IsNullOrWhiteSpace(contact.Email))
                return Result.Success();

            var editionName = subscription.Edition?.DisplayNameEn ?? subscription.Edition?.Name ?? "Your Plan";
            var chargeDate = subscription.TrialEndsAt ?? DateTime.UtcNow.AddDays(3);
            var cycleLabel = subscription.Type == SubscriptionType.Yearly ? "year" : "month";
            var price = $"{subscription.TotalAmount:N2} {subscription.Currency}";
            var billingUrl = await _urlResolver.GetTenantUrlAsync(
                subscription.TenantId, tenantInfo.Code, "entitlements/billing-dashboard", ct);

            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var content =
                P($"Hi {Strong(contact.DisplayName)},")
                + P($"Your free trial of {Em(editionName)} for {Strong(tenantInfo.Name)} ends in 3 days.")
                + Card(
                    $"<table style=\"width:100%;border-collapse:collapse;font-family:{FontStack};font-size:13px;\">"
                    + $"<tr><td style=\"color:{TextBody};padding:4px 0;\">First charge</td><td style=\"color:{TextPrimary};font-weight:600;text-align:right;\">{price} / {cycleLabel}</td></tr>"
                    + $"<tr><td style=\"color:{TextBody};padding:4px 0;\">Charge date</td><td style=\"color:{TextPrimary};font-weight:600;text-align:right;\">{chargeDate:MMMM d, yyyy}</td></tr>"
                    + "</table>",
                    "What happens next")
                + P("If you keep your subscription, no action is needed — everything continues seamlessly.")
                + Button(billingUrl, "Manage subscription →")
                + Muted("You can cancel anytime before the charge date and you won't be billed.");

            var body = Page(
                "Your trial ends in 3 days",
                $"Then {price}/{cycleLabel} — cancel anytime before",
                content,
                logoUrl,
                preheader: $"Your {editionName} trial ends {chargeDate:MMMM d} — then {price}/{cycleLabel}.");

            await _emailSender.ForRole(EmailSenderRole.Billing).SendEmailAsync(
                contact.Email,
                $"Your {editionName} trial ends in 3 days",
                body,
                ct);

            await _dunningRepo.AddAsync(new DunningNotification
            {
                Id = Guid.NewGuid(),
                SubscriptionId = subscription.Id,
                TenantId = subscription.TenantId,
                Stage = "TrialWillEnd",
                SentAt = DateTime.UtcNow,
                SentToEmail = contact.Email
            }, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Trial-will-end reminder sent for Subscription {SubId} (Tenant: {TenantId})",
                subscription.Id, subscription.TenantId);
        }
        catch (Exception ex)
        {
            // Reminder failure must not trigger Stripe retries of an otherwise-fine event
            _logger.LogWarning(ex,
                "Failed to send trial-will-end reminder for Stripe sub {StripeSubId}", stripeSubId);
        }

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
            subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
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

        // R6: invoice totals come from Stripe's ACTUAL amount_paid — a trial-start invoice
        // is $0 and must be recorded as $0, never as the subscription's list price.
        decimal? stripeAmountPaid = null;
        try
        {
            using var jsonDoc = System.Text.Json.JsonDocument.Parse(verification.RawJson);
            if (jsonDoc.RootElement.TryGetProperty("data", out var data) &&
                data.TryGetProperty("object", out var obj) &&
                obj.TryGetProperty("amount_paid", out var amountPaidProp))
            {
                stripeAmountPaid = amountPaidProp.GetInt64() / 100m;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "invoice.paid: could not parse amount_paid from raw JSON");
        }

        var invoice = await CreateInvoiceAsync(subscription, InvoiceStatus.Paid, stripeInvoiceId, ct, stripeAmountPaid);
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
            subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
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

        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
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
        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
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
                else if (subscription.Status == SubscriptionStatus.Trialing)
                {
                    // Trial converted to paid — Stripe charged the saved card at trial end.
                    subscription.Status = SubscriptionStatus.Active;
                    subscription.IsActive = true;
                    subscription.TrialEndsAt = null;
                    statusChanged = true;
                    _logger.LogInformation(
                        "Subscription {SubId} trial converted to Active (Tenant: {TenantId})",
                        subscription.Id, subscription.TenantId);
                }
                break;

            case "trialing":
                // Defensive sync — normally set during checkout.session.completed
                if (subscription.Status == SubscriptionStatus.PendingPayment)
                {
                    subscription.Status = SubscriptionStatus.Trialing;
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
            subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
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
    /// UserSubscription linked via scr_user_sub_id metadata.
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

        // ── Activate UserSubscription via scr_user_sub_id metadata ────────
        // This handles the Stripe Connect self-service checkout flow:
        //   Simulator → self-subscribe (PendingPayment) → Stripe Checkout → payment_intent.succeeded
        // The scr_user_sub_id is an AES-encrypted Guid set by the simulator in Stripe metadata.
        const string userSubKey = "scr_user_sub_id";
        if (verification.Metadata.TryGetValue(userSubKey, out var userSubIdStr) &&
            !string.IsNullOrWhiteSpace(userSubIdStr))
        {
            var userSubId = _enc.TryDecrypt(userSubIdStr) ?? Guid.Empty;

            // Fallback: try raw Guid parse (for dev/test with unencrypted IDs)
            if (userSubId == Guid.Empty && !Guid.TryParse(userSubIdStr, out userSubId))
            {
                _logger.LogWarning(
                    "Failed to decrypt/parse scr_user_sub_id '{EncryptedValue}' — skipping activation",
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

                    var billingCycle = verification.Metadata.GetValueOrDefault("scripeBillingCycle", "Monthly");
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

    private async Task<Result> HandleDirectSignupCheckoutCompleted(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        if (!TryGetPendingSignupSessionId(verification, out var pendingSessionId))
            return Error.Validation(
                "Billing.PendingSessionMissing",
                "Direct signup checkout metadata is missing the pending session reference.");

        var pendingSession = await _pendingSignupSessionRepo.GetByIdAsync(pendingSessionId, ct);
        if (pendingSession is null || pendingSession.IsDeleted)
            return Error.NotFound(
                "Billing.PendingSessionNotFound",
                "Direct signup pending session was not found.");

        if (string.Equals(pendingSession.Status, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation(
                "Direct signup pending session already completed. PendingSessionId={PendingSessionId}",
                pendingSession.Id);
            return Result.Success();
        }

        var incomingSessionId = verification.Metadata.GetValueOrDefault("stripe_checkout_session_id");
        if (string.IsNullOrWhiteSpace(incomingSessionId))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout session ID was missing from the webhook.",
                ct);
        }

        if (string.IsNullOrWhiteSpace(pendingSession.SessionId))
        {
            pendingSession.SessionId = incomingSessionId;
            _logger.LogWarning(
                "Direct signup pending session had no stored Stripe session ID; attaching from signed webhook. PendingSessionId={PendingSessionId}, StripeSessionId={StripeSessionId}",
                pendingSession.Id, incomingSessionId);
        }
        else if (!string.Equals(pendingSession.SessionId, incomingSessionId, StringComparison.Ordinal))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout session ID did not match the pending session.",
                ct);
        }

        if (!IsPaidCheckoutSession(verification))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout session completed without a paid payment status.",
                ct);
        }

        if (IsExpiredForStripeEvent(pendingSession, verification))
        {
            pendingSession.Notes =
                "Paid Stripe checkout arrived after local pending-session expiry; fulfillment continued to avoid paid-but-unprovisioned state.";
            _logger.LogCritical(
                "Paid direct signup checkout arrived after local expiry; continuing fulfillment. PendingSessionId={PendingSessionId}, StripeSessionId={StripeSessionId}, EventId={EventId}",
                pendingSession.Id, incomingSessionId, verification.EventId);
        }

        var metadataPrefix = _branding.MetricsPrefix;
        var metadataEditionId = GetMetadataValue(
            verification,
            StripeMetadataKeys.EditionId(metadataPrefix),
            "editionId");
        var metadataBillingCycle = GetMetadataValue(
            verification,
            StripeMetadataKeys.BillingCycle(metadataPrefix),
            "billingCycle");
        var metadataCurrency = GetMetadataValue(
            verification,
            StripeMetadataKeys.Currency(metadataPrefix),
            "currency");

        if (!string.Equals(metadataEditionId, pendingSession.EditionId, StringComparison.Ordinal))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout edition metadata did not match the pending session.",
                ct);
        }

        if (!string.Equals(metadataBillingCycle, pendingSession.BillingCycle, StringComparison.OrdinalIgnoreCase))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout billing cycle metadata did not match the pending session.",
                ct);
        }

        if (!string.Equals(metadataCurrency, pendingSession.Currency, StringComparison.OrdinalIgnoreCase))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout currency metadata did not match the pending session.",
                ct);
        }

        var editionId = _enc.TryDecrypt(pendingSession.EditionId);
        if (editionId is null)
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Pending session edition ID could not be decrypted.",
                ct);
        }

        if (!Enum.TryParse<Currency>(pendingSession.Currency, ignoreCase: true, out var currency) ||
            !Enum.TryParse<BillingCycle>(pendingSession.BillingCycle, ignoreCase: true, out var billingCycle))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Pending session currency or billing cycle was invalid.",
                ct);
        }

        var editionPrice = await _editionPriceRepo.GetAsync(editionId.Value, currency, billingCycle, ct);
        if (editionPrice is null)
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "No server-side price was configured for the pending session.",
                ct);
        }

        var amountTotal = TryReadAmountTotal(verification);
        if (amountTotal is null || Math.Abs(amountTotal.Value - editionPrice.Amount) > 0.01m)
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout amount did not match the server-side price.",
                ct);
        }

        if (string.Equals(pendingSession.Status, "Processing", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(pendingSession.TenantId))
            {
                return await CompleteRecoveredDirectSignupAsync(
                    pendingSession,
                    editionId.Value,
                    billingCycle,
                    currency,
                    amountTotal.Value,
                    verification,
                    ct);
            }

            return Error.Problem(
                "Billing.DirectCheckoutAlreadyProcessing",
                "Direct signup checkout fulfillment is already in progress; retry later.");
        }

        pendingSession.Status = "Processing";
        pendingSession.Notes = null;
        _pendingSignupSessionRepo.Update(pendingSession);
        await _unitOfWork.SaveChangesAsync(ct);

        TenantProvisionResult provision;
        try
        {
            provision = await _tenantProvisioner.ProvisionAsync(
                name: ResolveTenantName(pendingSession),
                code: ResolveDirectSignupCode(pendingSession.Id),
                adminEmail: pendingSession.ContactEmail,
                encryptedEditionId: pendingSession.EditionId,
                subscriptionType: ToSubscriptionType(billingCycle).ToString(),
                currency: currency.ToString(),
                description: $"Direct Stripe checkout pending session {pendingSession.Id}",
                negotiatedAmount: editionPrice.Amount,
                negotiatedCurrency: currency.ToString(),
                ct: ct);
        }
        catch (Exception ex)
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                $"Tenant provisioning failed after payment: {SanitizeFailure(ex.Message)}",
                ct);
        }

        if (string.IsNullOrWhiteSpace(provision.SubscriptionId) &&
            !string.IsNullOrWhiteSpace(provision.TenantId))
        {
            pendingSession.TenantId = provision.TenantId;
            _pendingSignupSessionRepo.Update(pendingSession);
            await _unitOfWork.SaveChangesAsync(ct);

            return await CompleteRecoveredDirectSignupAsync(
                pendingSession,
                editionId.Value,
                billingCycle,
                currency,
                amountTotal.Value,
                verification,
                ct);
        }

        if (!string.IsNullOrWhiteSpace(provision.EditionAssignmentError) ||
            string.IsNullOrWhiteSpace(provision.SubscriptionId))
        {
            pendingSession.TenantId = provision.TenantId;
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Tenant was created but edition assignment failed after payment.",
                ct);
        }

        var tenantId = _enc.TryDecrypt(provision.TenantId);
        var subscriptionId = _enc.TryDecrypt(provision.SubscriptionId);
        if (tenantId is null || subscriptionId is null)
        {
            pendingSession.TenantId = provision.TenantId;
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Provisioned tenant or subscription ID could not be decrypted after payment.",
                ct);
        }

        pendingSession.TenantId = provision.TenantId;
        _pendingSignupSessionRepo.Update(pendingSession);
        await _unitOfWork.SaveChangesAsync(ct);

        var subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId.Value, ct);
        if (subscription is null)
        {
            pendingSession.TenantId = provision.TenantId;
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Provisioned subscription was not found after payment.",
                ct);
        }

        subscription.PaymentGateway = PaymentGatewayType.Stripe;
        subscription.GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id");
        subscription.GatewaySubscriptionId = verification.Metadata.GetValueOrDefault("stripe_subscription_id");
        subscription.GatewayCheckoutSessionId = null;
        subscription.Status = SubscriptionStatus.Active;
        subscription.IsActive = true;
        _subscriptionRepo.Update(subscription);

        var sessionMode = verification.Metadata.GetValueOrDefault("stripe_session_mode") ?? "subscription";
        if (!string.Equals(sessionMode, "subscription", StringComparison.OrdinalIgnoreCase))
        {
            var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");
            var invoice = await CreateInvoiceAsync(
                subscription,
                InvoiceStatus.Paid,
                stripeInvoiceId,
                ct,
                gatewayActualTotal: amountTotal);
            invoice.PaidAt = DateTime.UtcNow;

            await CreateTransactionAsync(invoice, subscription.TenantId,
                TransactionStatus.Succeeded, verification, ct);

            await _publisher.Publish(
                new DomainEventNotification<InvoicePaidEvent>(
                    new InvoicePaidEvent(
                        InvoiceId: invoice.Id,
                        TenantId: subscription.TenantId,
                        Amount: invoice.Total,
                        GatewayTransactionId: verification.Metadata.GetValueOrDefault("stripe_payment_intent_id"),
                        InvoiceNumber: invoice.InvoiceNumber
                    )
                ),
                ct
            );
        }
        else
        {
            await CreateStandaloneTransactionAsync(subscription.TenantId,
                TransactionStatus.Succeeded, verification, ct);
        }

        pendingSession.Status = "Completed";
        pendingSession.TenantId = provision.TenantId;
        pendingSession.StripePaymentIntentId = verification.Metadata.GetValueOrDefault("stripe_payment_intent_id");
        pendingSession.Notes = null;
        _pendingSignupSessionRepo.Update(pendingSession);

        await _unitOfWork.SaveChangesAsync(ct);

        _featureCache.InvalidateTenant(subscription.TenantId);
        await PublishSubscriptionChangedAsync(subscription, "Active", ct);

        _logger.LogInformation(
            "Direct signup checkout fulfilled. PendingSessionId={PendingSessionId}, TenantId={TenantId}, SubscriptionId={SubscriptionId}",
            pendingSession.Id, subscription.TenantId, subscription.Id);

        return Result.Success();
    }

    private async Task<Result> HandleCheckoutAsyncPaymentFailed(
        WebhookVerificationResult verification, CancellationToken ct)
    {
        if (!TryGetPendingSignupSessionId(verification, out var pendingSessionId))
            return Result.Success();

        var pendingSession = await _pendingSignupSessionRepo.GetByIdAsync(pendingSessionId, ct);
        if (pendingSession is null ||
            string.Equals(pendingSession.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            return Result.Success();

        pendingSession.Status = "Failed";
        pendingSession.Notes = "Stripe asynchronous payment failed.";
        _pendingSignupSessionRepo.Update(pendingSession);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogWarning(
            "Direct signup async payment failed. PendingSessionId={PendingSessionId}",
            pendingSessionId);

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

    private async Task<Result> CompleteRecoveredDirectSignupAsync(
        PendingSignupSession pendingSession,
        Guid editionId,
        BillingCycle billingCycle,
        Currency currency,
        decimal amountTotal,
        WebhookVerificationResult verification,
        CancellationToken ct)
    {
        var encryptedTenantId = pendingSession.TenantId;
        if (string.IsNullOrWhiteSpace(encryptedTenantId))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session did not have a tenant reference.",
                ct);
        }

        var tenantId = _enc.TryDecrypt(encryptedTenantId);
        if (tenantId is null)
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session had an invalid tenant reference.",
                ct);
        }

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId.Value, ct);
        if (subscription is null)
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session had a tenant reference but no active subscription.",
                ct);
        }

        if (subscription.EditionId != editionId ||
            subscription.Currency != currency ||
            subscription.Type != ToSubscriptionType(billingCycle))
        {
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session subscription did not match the paid checkout.",
                ct);
        }

        subscription.PaymentGateway = PaymentGatewayType.Stripe;
        subscription.GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id");
        subscription.GatewaySubscriptionId = verification.Metadata.GetValueOrDefault("stripe_subscription_id");
        subscription.GatewayCheckoutSessionId = null;
        subscription.Status = SubscriptionStatus.Active;
        subscription.IsActive = true;
        _subscriptionRepo.Update(subscription);

        var sessionMode = verification.Metadata.GetValueOrDefault("stripe_session_mode") ?? "subscription";
        if (!string.Equals(sessionMode, "subscription", StringComparison.OrdinalIgnoreCase))
        {
            var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");
            var invoice = await CreateInvoiceAsync(
                subscription,
                InvoiceStatus.Paid,
                stripeInvoiceId,
                ct,
                gatewayActualTotal: amountTotal);
            invoice.PaidAt = DateTime.UtcNow;

            await CreateTransactionAsync(invoice, subscription.TenantId,
                TransactionStatus.Succeeded, verification, ct);

            await _publisher.Publish(
                new DomainEventNotification<InvoicePaidEvent>(
                    new InvoicePaidEvent(
                        InvoiceId: invoice.Id,
                        TenantId: subscription.TenantId,
                        Amount: invoice.Total,
                        GatewayTransactionId: verification.Metadata.GetValueOrDefault("stripe_payment_intent_id"),
                        InvoiceNumber: invoice.InvoiceNumber
                    )
                ),
                ct
            );
        }
        else
        {
            await CreateStandaloneTransactionAsync(subscription.TenantId,
                TransactionStatus.Succeeded, verification, ct);
        }

        pendingSession.Status = "Completed";
        pendingSession.StripePaymentIntentId = verification.Metadata.GetValueOrDefault("stripe_payment_intent_id");
        pendingSession.Notes = null;
        _pendingSignupSessionRepo.Update(pendingSession);

        await _unitOfWork.SaveChangesAsync(ct);

        _featureCache.InvalidateTenant(subscription.TenantId);
        await PublishSubscriptionChangedAsync(subscription, "Active", ct);

        _logger.LogCritical(
            "Recovered direct signup checkout from Processing state. PendingSessionId={PendingSessionId}, TenantId={TenantId}, SubscriptionId={SubscriptionId}",
            pendingSession.Id, subscription.TenantId, subscription.Id);

        return Result.Success();
    }

    private async Task<StripeEventRegistration> TryRegisterStripeEventAsync(
        WebhookVerificationResult verification,
        CancellationToken ct)
    {
        var existing = await _stripeEventLogRepo.GetByEventIdAsync(verification.EventId, ct);
        if (existing is not null)
        {
            if (string.Equals(existing.Status, "Failed", StringComparison.OrdinalIgnoreCase) ||
                IsStaleProcessingEvent(existing))
            {
                var previousStatus = existing.Status;
                existing.Status = "Processing";
                existing.ErrorMessage = null;
                existing.ProcessedAt = DateTime.UtcNow;
                _stripeEventLogRepo.Update(existing);
                await _unitOfWork.SaveChangesAsync(ct);

                _logger.LogWarning(
                    "Retrying Stripe event. EventId={EventId}, PreviousStatus={Status}",
                    verification.EventId, previousStatus);
                return StripeEventRegistration.Accepted(existing);
            }

            if (string.Equals(existing.Status, "Processing", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Duplicate Stripe event is already processing. EventId={EventId}",
                    verification.EventId);
                return StripeEventRegistration.AlreadyProcessing();
            }

            _logger.LogInformation(
                "Duplicate Stripe event skipped. EventId={EventId}, Status={Status}",
                verification.EventId, existing.Status);
            return StripeEventRegistration.DuplicateTerminal();
        }

        var eventLog = new StripeEventLog
        {
            Id = Guid.NewGuid(),
            StripeEventId = verification.EventId,
            EventType = verification.EventType,
            Status = "Processing",
            ProcessedAt = DateTime.UtcNow,
            IsActive = true,
        };

        try
        {
            await _stripeEventLogRepo.AddAsync(eventLog, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return StripeEventRegistration.Accepted(eventLog);
        }
        catch (Exception ex)
        {
            try
            {
                existing = await _stripeEventLogRepo.GetByEventIdAsync(verification.EventId, ct);
                if (existing is not null)
                {
                    if (string.Equals(existing.Status, "Processing", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning(
                            "Concurrent duplicate Stripe event is already processing. EventId={EventId}",
                            verification.EventId);
                        return StripeEventRegistration.AlreadyProcessing();
                    }

                    _logger.LogInformation(
                        "Concurrent duplicate Stripe event skipped. EventId={EventId}, Status={Status}",
                        verification.EventId, existing.Status);
                    return StripeEventRegistration.DuplicateTerminal();
                }
            }
            catch
            {
                // Preserve the original persistence failure below.
            }

            _logger.LogError(ex,
                "Failed to durably register Stripe event before side effects. EventId={EventId}",
                verification.EventId);
            throw;
        }
    }

    private static bool IsSupportedStripeEvent(string eventType) =>
        eventType is
            "checkout.session.completed" or
            "checkout.session.async_payment_succeeded" or
            "checkout.session.async_payment_failed" or
            "checkout.session.expired" or
            "invoice.paid" or
            "invoice.payment_failed" or
            "customer.subscription.deleted" or
            "customer.subscription.updated" or
            "customer.subscription.trial_will_end" or
            "charge.refunded" or
            "payment_intent.succeeded";

    private static string ResolveEventStatus(string eventType, Result result)
    {
        if (!result.IsFailure)
            return IsSupportedStripeEvent(eventType) ? "Completed" : "Ignored";

        return result.Error.Code == "Billing.DirectCheckoutFulfillmentFailed"
            ? "RequiresReview"
            : "Failed";
    }

    private static bool IsStaleProcessingEvent(StripeEventLog existing) =>
        string.Equals(existing.Status, "Processing", StringComparison.OrdinalIgnoreCase) &&
        existing.ProcessedAt < DateTime.UtcNow.AddMinutes(-5);

    private enum StripeEventRegistrationStatus
    {
        Accepted = 1,
        DuplicateTerminal = 2,
        AlreadyProcessing = 3,
    }

    private sealed record StripeEventRegistration(
        StripeEventRegistrationStatus Status,
        StripeEventLog? EventLog)
    {
        public static StripeEventRegistration Accepted(StripeEventLog eventLog) =>
            new(StripeEventRegistrationStatus.Accepted, eventLog);

        public static StripeEventRegistration DuplicateTerminal() =>
            new(StripeEventRegistrationStatus.DuplicateTerminal, null);

        public static StripeEventRegistration AlreadyProcessing() =>
            new(StripeEventRegistrationStatus.AlreadyProcessing, null);
    }

    private bool IsDirectSignupCheckout(WebhookVerificationResult verification)
    {
        var flowKey = StripeMetadataKeys.CheckoutFlow(_branding.MetricsPrefix);
        return string.Equals(
                   verification.Metadata.GetValueOrDefault(flowKey),
                   StripeMetadataKeys.DirectSignupFlow,
                   StringComparison.OrdinalIgnoreCase) ||
               TryGetPendingSignupSessionId(verification, out _);
    }

    private bool TryGetPendingSignupSessionId(
        WebhookVerificationResult verification,
        out Guid pendingSessionId)
    {
        pendingSessionId = Guid.Empty;

        var raw = GetMetadataValue(
            verification,
            StripeMetadataKeys.PendingSignupSessionId(_branding.MetricsPrefix),
            "pendingSessionId",
            "pending_session_id");

        return Guid.TryParse(raw, out pendingSessionId);
    }

    private static string? GetMetadataValue(
        WebhookVerificationResult verification,
        string key,
        params string[] fallbacks)
    {
        if (verification.Metadata.TryGetValue(key, out var value) &&
            !string.IsNullOrWhiteSpace(value))
            return value;

        foreach (var fallback in fallbacks)
        {
            if (verification.Metadata.TryGetValue(fallback, out value) &&
                !string.IsNullOrWhiteSpace(value))
                return value;
        }

        return null;
    }

    private static bool IsPaidCheckoutSession(WebhookVerificationResult verification)
    {
        var status = verification.Metadata.GetValueOrDefault("stripe_payment_status");
        return string.Equals(status, "paid", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(status, "no_payment_required", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsExpiredForStripeEvent(
        PendingSignupSession pendingSession,
        WebhookVerificationResult verification)
    {
        var rawEventCreated = verification.Metadata.GetValueOrDefault("stripe_event_created_utc");
        if (DateTime.TryParse(
                rawEventCreated,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var eventCreatedUtc))
        {
            return eventCreatedUtc > pendingSession.ExpiresAt;
        }

        return DateTime.UtcNow > pendingSession.ExpiresAt;
    }

    private static decimal? TryReadAmountTotal(WebhookVerificationResult verification)
    {
        var rawAmount = verification.Metadata.GetValueOrDefault("amount_total");
        return decimal.TryParse(
            rawAmount,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var amount)
            ? amount
            : null;
    }

    private async Task<Result> FailPendingSignupSessionAsync(
        PendingSignupSession pendingSession,
        string reason,
        CancellationToken ct)
    {
        pendingSession.Status = "Failed";
        pendingSession.Notes = SanitizeFailure(reason);
        _pendingSignupSessionRepo.Update(pendingSession);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogError(
            "Direct signup checkout fulfillment failed. PendingSessionId={PendingSessionId}, Reason={Reason}",
            pendingSession.Id, pendingSession.Notes);

        return Error.Problem(
            "Billing.DirectCheckoutFulfillmentFailed",
            "Direct signup checkout fulfillment failed and requires review.");
    }

    private static string ResolveTenantName(PendingSignupSession pendingSession)
    {
        var name = string.IsNullOrWhiteSpace(pendingSession.CompanyName)
            ? pendingSession.ContactEmail.Split('@')[0]
            : pendingSession.CompanyName.Trim();

        return name.Length <= 200 ? name : name[..200];
    }

    private static string ResolveDirectSignupCode(Guid pendingSessionId) =>
        $"signup-{pendingSessionId:N}";

    private static SubscriptionType ToSubscriptionType(BillingCycle billingCycle) =>
        billingCycle switch
        {
            BillingCycle.Monthly => SubscriptionType.Monthly,
            BillingCycle.Yearly => SubscriptionType.Yearly,
            BillingCycle.Lifetime => SubscriptionType.Lifetime,
            _ => SubscriptionType.Monthly,
        };

    private static string SanitizeFailure(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Processing failed.";

        var sanitized = message
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Trim();

        return sanitized.Length <= 500 ? sanitized : sanitized[..500];
    }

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
        CancellationToken ct,
        decimal? gatewayActualTotal = null)
    {
        var seq = await _invoiceRepo.GetNextSequenceNumberAsync(ct);
        var invoiceNumber = $"INV-{DateTime.UtcNow:yyyy}-{seq:D5}";

        // R6: when the gateway reports the actual charged amount (invoice.paid), it wins —
        // a $0 trial-start invoice must be recorded as $0, not the subscription list price.
        var subTotal = gatewayActualTotal ?? subscription.TotalAmount;
        var discount = gatewayActualTotal.HasValue ? 0m : subscription.PromotionDiscount;

        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            TenantId = subscription.TenantId,
            SubscriptionId = subscription.Id,
            InvoiceNumber = invoiceNumber,
            Currency = subscription.Currency,
            SubTotal = subTotal,
            DiscountAmount = discount,
            TaxAmount = 0m,
            Total = Math.Max(0m, subTotal - discount), // L-02: Guard against negative totals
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
                    UnitPrice = subTotal,
                    Total = subTotal,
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

    /// <summary>
    /// Records a webhook event as a PaymentTransaction WITHOUT a local invoice —
    /// used for subscription-mode checkout completions where invoice.paid is the
    /// sole invoice-creation path (R6/R7) but the event must still be idempotency-keyed.
    /// </summary>
    private async Task CreateStandaloneTransactionAsync(
        Guid tenantId,
        TransactionStatus status,
        WebhookVerificationResult verification,
        CancellationToken ct)
    {
        decimal amount = 0m;
        if (verification.Metadata.TryGetValue("amount_total", out var totalStr))
            decimal.TryParse(totalStr, out amount);

        var currencyStr = verification.Metadata.GetValueOrDefault("currency") ?? "usd";
        _ = Enum.TryParse<Currency>(currencyStr, ignoreCase: true, out var parsedCurrency);
        if (parsedCurrency == 0) parsedCurrency = Currency.USD;

        var rawJson = verification.RawJson;
        await _transactionRepo.AddAsync(new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            InvoiceId = null,
            TenantId = tenantId,
            Gateway = PaymentGatewayType.Stripe,
            GatewayTransactionId = verification.EventId,
            GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id"),
            Amount = amount,
            Currency = parsedCurrency,
            Status = status,
            GatewayResponse = rawJson?.Length > 3900 ? rawJson[..3900] : rawJson,
            ProcessedAt = DateTime.UtcNow,
        }, ct);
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
            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var body = BuildPaymentFailedEmailBody(
                adminName, tenantInfo.Name, editionName, failureReason, graceDays, billingUrl, logoUrl);

            await _emailSender.ForRole(EmailSenderRole.Billing).SendEmailAsync(contact.Email, subject, body, ct);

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
        string failureReason, int graceDays, string billingUrl, string? logoUrl)
    {
        var content =
            P($"Hi {Strong(adminName)},")
            + P($"We attempted to charge your payment method for the {Em(editionName)} subscription for {Strong(tenantName)}, but the payment was declined.")
            + Callout($"<strong>Reason:</strong> {failureReason}", EmailTone.Warning)
            + Card(
                $"<ul style=\"margin:0;padding:0 0 0 20px;font-family:{FontStack};font-size:13px;line-height:2;color:{TextBody};\">"
                + $"<li>Your account remains <strong style=\"color:{TextPrimary};\">fully active</strong> for the next <strong style=\"color:{TextPrimary};\">{graceDays} day(s)</strong></li>"
                + "<li>We'll automatically retry the payment</li>"
                + "<li>If payment fails after the grace period, your account may be downgraded</li>"
                + "</ul>",
                "What happens next?")
            + Button(billingUrl, "Update Payment Method →")
            + Muted("If you believe this is an error, please check with your bank or contact our support team.");

        return Page(
            "Payment failed 💳",
            "We couldn't process your subscription payment",
            content,
            logoUrl,
            preheader: $"Your {editionName} payment was declined — {graceDays} day(s) to fix it.");
    }
}
