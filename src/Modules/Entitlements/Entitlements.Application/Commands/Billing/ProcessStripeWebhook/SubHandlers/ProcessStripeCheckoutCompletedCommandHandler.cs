// FILE-EXCEPTION: file length
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Idempotency;
using Core.Application.Settings;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

/// <summary>
/// Command payload record used to execute state changes for process stripe checkout completed command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessStripeCheckoutCompletedCommand(WebhookVerificationResult Verification)
    : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessStripeCheckoutCompleted"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessStripeCheckoutCompletedCommandHandler
    : IRequestHandler<ProcessStripeCheckoutCompletedCommand, Result>
{
    private readonly IPaymentGatewayResolver _paymentGatewayResolver;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IEditionPriceRepository _editionPriceRepo;
    private readonly IPendingSignupSessionRepository _pendingSignupSessionRepo;
    private readonly IStripeWebhookHelper _helper;
    private readonly ITenantProvisioner _tenantProvisioner;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;
    private readonly IFeatureCache _featureCache;
    private readonly IIdEncryptionService _enc;
    private readonly BrandingSettings _branding;
    private readonly ILogger<ProcessStripeCheckoutCompletedCommandHandler> _logger;

    public ProcessStripeCheckoutCompletedCommandHandler(
        IPaymentGatewayResolver paymentGatewayResolver,
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IPaymentTransactionRepository transactionRepo,
        IEditionRepository editionRepo,
        IEditionPriceRepository editionPriceRepo,
        IPendingSignupSessionRepository pendingSignupSessionRepo,
        IStripeWebhookHelper helper,
        ITenantProvisioner tenantProvisioner,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        IFeatureCache featureCache,
        IIdEncryptionService enc,
        IOptions<BrandingSettings> branding,
        ILogger<ProcessStripeCheckoutCompletedCommandHandler> logger
    )
    {
        _paymentGatewayResolver = paymentGatewayResolver;
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _transactionRepo = transactionRepo;
        _editionRepo = editionRepo;
        _editionPriceRepo = editionPriceRepo;
        _pendingSignupSessionRepo = pendingSignupSessionRepo;
        _helper = helper;
        _tenantProvisioner = tenantProvisioner;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _featureCache = featureCache;
        _enc = enc;
        _branding = branding.Value;
        _logger = logger;
    }

    public async Task<Result> Handle(
        ProcessStripeCheckoutCompletedCommand request,
        CancellationToken ct
    )
    {
        var verification = request.Verification;

        if (_helper.IsDirectSignupCheckout(verification))
            return await HandleDirectSignupCheckoutCompleted(verification, ct);

        var gatewayTransactionId = StripeWebhookTransactionIds.Resolve(verification);
        var existingTx = await _transactionRepo.GetByGatewayTransactionIdAsync(
            gatewayTransactionId,
            ct
        );
        if (existingTx != null)
        {
            _logger.LogInformation(
                "checkout.session.completed already has a transaction (EventId: {EventId}); replaying completion side effects if needed",
                verification.EventId
            );
            return await ReplayCheckoutCompletionEventsAsync(verification, ct);
        }

        var subscriptionKey = StripeMetadataKeys.SubscriptionId(_branding.MetricsPrefix);
        if (
            !verification.Metadata.TryGetValue(subscriptionKey, out var subIdStr)
            || !Guid.TryParse(subIdStr, out var subscriptionId)
        )
        {
            _logger.LogWarning(
                "checkout.session.completed missing {MetadataKey} metadata (EventId: {EventId})",
                subscriptionKey,
                verification.EventId
            );
            return Result.Success();
        }

        var subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);
        if (subscription == null)
        {
            _logger.LogWarning(
                "Subscription {SubscriptionId} not found for checkout.session.completed",
                subscriptionId
            );
            return Result.Success();
        }

        var incomingSessionId = verification.Metadata.GetValueOrDefault(
            "stripe_checkout_session_id"
        );
        var stripeSubIdStr = verification.Metadata.GetValueOrDefault("stripe_subscription_id");

        var isSelfServiceSignup = !string.IsNullOrEmpty(subscription.GatewayCheckoutSessionId);
        if (
            isSelfServiceSignup
            && !string.IsNullOrEmpty(incomingSessionId)
            && !string.Equals(
                subscription.GatewayCheckoutSessionId,
                incomingSessionId,
                StringComparison.Ordinal
            )
        )
        {
            _logger.LogCritical(
                "STALE checkout session {IncomingSessionId} completed for Subscription {SubscriptionId} "
                    + "(expected {ExpectedSessionId}). Canceling stray gateway subscription {StripeSubId}. "
                    + "OPS: verify the customer was refunded for the stray payment.",
                incomingSessionId,
                subscription.Id,
                subscription.GatewayCheckoutSessionId,
                stripeSubIdStr
            );

            if (!string.IsNullOrEmpty(stripeSubIdStr))
            {
                try
                {
                    await _paymentGatewayResolver
                        .Resolve(PaymentGatewayType.Stripe)
                        .CancelSubscriptionAsync(stripeSubIdStr, immediately: true, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to cancel stray Stripe subscription {StripeSubId} — cancel manually in the Dashboard.",
                        stripeSubIdStr
                    );
                }
            }
            return Result.Success();
        }

        if (verification.Metadata.TryGetValue("stripe_customer_id", out var customerId))
            subscription.GatewayCustomerId = customerId;
        if (!string.IsNullOrEmpty(stripeSubIdStr))
            subscription.GatewaySubscriptionId = stripeSubIdStr;

        var isTrialing = false;
        DateTime? trialEndsAt = null;
        if (!string.IsNullOrEmpty(stripeSubIdStr))
        {
            try
            {
                var gatewaySub = await _paymentGatewayResolver
                    .Resolve(PaymentGatewayType.Stripe)
                    .GetSubscriptionAsync(stripeSubIdStr, ct);
                if (
                    gatewaySub != null
                    && string.Equals(
                        gatewaySub.Status,
                        "trialing",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    isTrialing = true;
                    trialEndsAt = gatewaySub.TrialEnd;
                }
            }
            catch (NotSupportedException) { }
        }

        var wasActivated = false;
        if (subscription.Status == SubscriptionStatus.PendingPayment)
        {
            subscription.Status = isTrialing
                ? SubscriptionStatus.Trialing
                : SubscriptionStatus.Active;
            subscription.IsActive = true;
            subscription.StartDate = DateTime.UtcNow;
            if (isTrialing)
                subscription.TrialEndsAt = trialEndsAt;
            subscription.GatewayCheckoutSessionId = null;
            wasActivated = true;
            _logger.LogInformation(
                "Subscription {SubscriptionId} activated ({Status}) for Tenant {TenantId}",
                subscription.Id,
                subscription.Status,
                subscription.TenantId
            );
        }

        if (
            verification.Metadata.TryGetValue("amount_discount", out var discountStr)
            && decimal.TryParse(discountStr, out var discountAmount)
            && discountAmount > 0
        )
        {
            subscription.PromotionDiscount = discountAmount;
        }

        var sessionMode = verification.Metadata.GetValueOrDefault("stripe_session_mode")
            ?? "subscription";
        if (!string.Equals(sessionMode, "subscription", StringComparison.OrdinalIgnoreCase))
        {
            var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");
            var invoice = await _helper.CreateInvoiceAsync(
                subscription,
                InvoiceStatus.Paid,
                stripeInvoiceId,
                ct
            );
            invoice.PaidAt = DateTime.UtcNow;

            await _helper.CreateTransactionAsync(
                invoice,
                subscription.TenantId,
                TransactionStatus.Succeeded,
                verification,
                ct
            );

            await _publisher.Publish(
                new DomainEventNotification<InvoicePaidEvent>(
                    new InvoicePaidEvent(
                        InvoiceId: invoice.Id,
                        TenantId: subscription.TenantId,
                        Amount: invoice.Total,
                        GatewayTransactionId: verification.Metadata.GetValueOrDefault(
                            "stripe_transaction_id"
                        ),
                        InvoiceNumber: invoice.InvoiceNumber
                    )
                ),
                ct
            );
        }
        else
        {
            await _helper.CreateStandaloneTransactionAsync(
                subscription.TenantId,
                TransactionStatus.Succeeded,
                verification,
                ct
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);

        if (wasActivated)
        {
            _featureCache.InvalidateTenant(subscription.TenantId);
            await _helper.PublishSubscriptionChangedAsync(
                subscription,
                isTrialing ? "Trialing" : "Active",
                ct
            );
        }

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

    private async Task<Result> ReplayCheckoutCompletionEventsAsync(
        WebhookVerificationResult verification,
        CancellationToken ct
    )
    {
        var subscriptionKey = StripeMetadataKeys.SubscriptionId(_branding.MetricsPrefix);
        if (
            !verification.Metadata.TryGetValue(subscriptionKey, out var subIdStr)
            || !Guid.TryParse(subIdStr, out var subscriptionId)
        )
        {
            return Result.Success();
        }

        var subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);
        if (subscription is null)
            return Result.Success();

        if (subscription.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing)
        {
            _featureCache.InvalidateTenant(subscription.TenantId);
            await _helper.PublishSubscriptionChangedAsync(
                subscription,
                subscription.Status == SubscriptionStatus.Trialing ? "Trialing" : "Active",
                ct
            );
        }

        var incomingSessionId = verification.Metadata.GetValueOrDefault(
            "stripe_checkout_session_id"
        );
        if (
            !string.IsNullOrEmpty(incomingSessionId)
            && subscription.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing
        )
        {
            await _publisher.Publish(
                new SignupCheckoutCompletedEvent(
                    TenantId: subscription.TenantId,
                    CheckoutSessionId: incomingSessionId,
                    StripeSubscriptionId: verification.Metadata.GetValueOrDefault(
                        "stripe_subscription_id"
                    ),
                    StripeCustomerId: verification.Metadata.GetValueOrDefault("stripe_customer_id"),
                    IsTrialing: subscription.Status == SubscriptionStatus.Trialing,
                    TrialEndsAt: subscription.TrialEndsAt
                ),
                ct
            );
        }

        return Result.Success();
    }

    private async Task<Result> HandleDirectSignupCheckoutCompleted(
        WebhookVerificationResult verification,
        CancellationToken ct
    )
    {
        if (!_helper.TryGetPendingSignupSessionId(verification, out var pendingSessionId))
            return Error.Validation(
                "Billing.PendingSessionMissing",
                "Direct signup checkout metadata is missing the pending session reference."
            );

        var pendingSession = await _pendingSignupSessionRepo.GetByIdAsync(pendingSessionId, ct);
        if (pendingSession is null || pendingSession.IsDeleted)
            return Error.NotFound(
                "Billing.PendingSessionNotFound",
                "Direct signup pending session was not found."
            );

        if (string.Equals(pendingSession.Status, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation(
                "Direct signup pending session already completed. PendingSessionId={PendingSessionId}",
                pendingSession.Id
            );
            return Result.Success();
        }

        var incomingSessionId = verification.Metadata.GetValueOrDefault(
            "stripe_checkout_session_id"
        );
        if (string.IsNullOrWhiteSpace(incomingSessionId))
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout session ID was missing from the webhook.",
                ct
            );
        }

        if (string.IsNullOrWhiteSpace(pendingSession.SessionId))
        {
            pendingSession.SessionId = incomingSessionId;
            _logger.LogWarning(
                "Direct signup pending session had no stored Stripe session ID; attaching from signed webhook. PendingSessionId={PendingSessionId}, StripeSessionId={StripeSessionId}",
                pendingSession.Id,
                incomingSessionId
            );
        }
        else if (
            !string.Equals(pendingSession.SessionId, incomingSessionId, StringComparison.Ordinal)
        )
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout session ID did not match the pending session.",
                ct
            );
        }

        if (!_helper.IsPaidCheckoutSession(verification))
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout session completed without a paid payment status.",
                ct
            );
        }

        if (_helper.IsExpiredForStripeEvent(pendingSession, verification))
        {
            pendingSession.Notes =
                "Paid Stripe checkout arrived after local pending-session expiry; fulfillment continued to avoid paid-but-unprovisioned state.";
            _logger.LogCritical(
                "Paid direct signup checkout arrived after local expiry; continuing fulfillment. PendingSessionId={PendingSessionId}, StripeSessionId={StripeSessionId}, EventId={EventId}",
                pendingSession.Id,
                incomingSessionId,
                verification.EventId
            );
        }

        var metadataPrefix = _branding.MetricsPrefix;
        var metadataEditionId = _helper.GetMetadataValue(
            verification,
            StripeMetadataKeys.EditionId(metadataPrefix),
            "editionId"
        );
        var metadataBillingCycle = _helper.GetMetadataValue(
            verification,
            StripeMetadataKeys.BillingCycle(metadataPrefix),
            "billingCycle"
        );
        var metadataCurrency = _helper.GetMetadataValue(
            verification,
            StripeMetadataKeys.Currency(metadataPrefix),
            "currency"
        );

        if (!string.Equals(metadataEditionId, pendingSession.EditionId, StringComparison.Ordinal))
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout edition metadata did not match the pending session.",
                ct
            );
        }

        if (
            !string.Equals(
                metadataBillingCycle,
                pendingSession.BillingCycle,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout billing cycle metadata did not match the pending session.",
                ct
            );
        }

        if (
            !string.Equals(
                metadataCurrency,
                pendingSession.Currency,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout currency metadata did not match the pending session.",
                ct
            );
        }

        var gatewayCurrency = verification.Metadata.GetValueOrDefault("currency");
        if (
            !string.IsNullOrWhiteSpace(gatewayCurrency)
            && !string.Equals(
                gatewayCurrency,
                pendingSession.Currency,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout gateway currency did not match the pending session.",
                ct
            );
        }

        var editionId = _enc.TryDecrypt(pendingSession.EditionId);
        if (editionId is null)
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Pending session edition ID could not be decrypted.",
                ct
            );
        }

        if (
            !Enum.TryParse<Currency>(pendingSession.Currency, ignoreCase: true, out var currency)
            || !Enum.TryParse<BillingCycle>(
                pendingSession.BillingCycle,
                ignoreCase: true,
                out var billingCycle
            )
        )
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Pending session currency or billing cycle was invalid.",
                ct
            );
        }

        var editionPrice = await _editionPriceRepo.GetAsync(
            editionId.Value,
            currency,
            billingCycle,
            ct
        );
        if (editionPrice is null)
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "No server-side price was configured for the pending session.",
                ct
            );
        }

        var amountTotal = _helper.TryReadAmountTotal(verification);
        if (amountTotal is null || Math.Abs(amountTotal.Value - editionPrice.Amount) > 0.01m)
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Stripe checkout amount did not match the server-side price.",
                ct
            );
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
                    ct
                );
            }

            return Error.Problem(
                "Billing.DirectCheckoutAlreadyProcessing",
                "Direct signup checkout fulfillment is already in progress; retry later."
            );
        }

        pendingSession.Status = "Processing";
        pendingSession.Notes = null;
        _pendingSignupSessionRepo.Update(pendingSession);
        await _unitOfWork.SaveChangesAsync(ct);

        TenantProvisionResult provision;
        try
        {
            provision = await _tenantProvisioner.ProvisionAsync(
                name: _helper.ResolveTenantName(pendingSession),
                code: _helper.ResolveDirectSignupCode(pendingSession.Id),
                adminEmail: pendingSession.ContactEmail,
                encryptedEditionId: pendingSession.EditionId,
                subscriptionType: _helper.ToSubscriptionType(billingCycle).ToString(),
                currency: currency.ToString(),
                description: $"Direct Stripe checkout pending session {pendingSession.Id}",
                negotiatedAmount: editionPrice.Amount,
                negotiatedCurrency: currency.ToString(),
                ct: ct,
                skipPayment: true
            );
        }
        catch (Exception ex)
        {
            return await _helper.MarkPendingSignupSessionRecoveryPendingAsync(
                pendingSession,
                $"Tenant provisioning failed after payment: {_helper.SanitizeFailure(ex.Message)}",
                ct
            );
        }

        if (
            string.IsNullOrWhiteSpace(provision.SubscriptionId)
            && !string.IsNullOrWhiteSpace(provision.TenantId)
        )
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
                ct
            );
        }

        if (
            !string.IsNullOrWhiteSpace(provision.EditionAssignmentError)
            || string.IsNullOrWhiteSpace(provision.SubscriptionId)
        )
        {
            pendingSession.TenantId = provision.TenantId;
            return await _helper.MarkPendingSignupSessionRecoveryPendingAsync(
                pendingSession,
                "Tenant was created but edition assignment failed after payment.",
                ct
            );
        }

        var tenantId = _enc.TryDecrypt(provision.TenantId);
        var subscriptionId = _enc.TryDecrypt(provision.SubscriptionId);
        if (tenantId is null || subscriptionId is null)
        {
            pendingSession.TenantId = provision.TenantId;
            return await _helper.MarkPendingSignupSessionRecoveryPendingAsync(
                pendingSession,
                "Provisioned tenant or subscription ID could not be decrypted after payment.",
                ct
            );
        }

        pendingSession.TenantId = provision.TenantId;
        _pendingSignupSessionRepo.Update(pendingSession);
        await _unitOfWork.SaveChangesAsync(ct);

        var subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId.Value, ct);
        if (subscription is null)
        {
            pendingSession.TenantId = provision.TenantId;
            return await _helper.MarkPendingSignupSessionRecoveryPendingAsync(
                pendingSession,
                "Provisioned subscription was not found after payment.",
                ct
            );
        }

        subscription.PaymentGateway = PaymentGatewayType.Stripe;
        subscription.GatewayCustomerId = verification.Metadata.GetValueOrDefault(
            "stripe_customer_id"
        );
        subscription.GatewaySubscriptionId = verification.Metadata.GetValueOrDefault(
            "stripe_subscription_id"
        );
        subscription.GatewayCheckoutSessionId = null;
        subscription.Status = SubscriptionStatus.Active;
        subscription.IsActive = true;
        _subscriptionRepo.Update(subscription);

        var sessionMode = verification.Metadata.GetValueOrDefault("stripe_session_mode")
            ?? "subscription";
        if (!string.Equals(sessionMode, "subscription", StringComparison.OrdinalIgnoreCase))
        {
            var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");
            var invoice = await _helper.CreateInvoiceAsync(
                subscription,
                InvoiceStatus.Paid,
                stripeInvoiceId,
                ct,
                gatewayActualTotal: amountTotal
            );
            invoice.PaidAt = DateTime.UtcNow;

            await _helper.CreateTransactionAsync(
                invoice,
                subscription.TenantId,
                TransactionStatus.Succeeded,
                verification,
                ct
            );

            await _publisher.Publish(
                new DomainEventNotification<InvoicePaidEvent>(
                    new InvoicePaidEvent(
                        InvoiceId: invoice.Id,
                        TenantId: subscription.TenantId,
                        Amount: invoice.Total,
                        GatewayTransactionId: verification.Metadata.GetValueOrDefault(
                            "stripe_payment_intent_id"
                        ),
                        InvoiceNumber: invoice.InvoiceNumber
                    )
                ),
                ct
            );
        }
        else
        {
            await _helper.CreateStandaloneTransactionAsync(
                subscription.TenantId,
                TransactionStatus.Succeeded,
                verification,
                ct
            );
        }

        _featureCache.InvalidateTenant(subscription.TenantId);
        await _helper.PublishSubscriptionChangedAsync(subscription, "Active", ct);

        pendingSession.Status = "Completed";
        pendingSession.TenantId = provision.TenantId;
        pendingSession.StripePaymentIntentId = verification.Metadata.GetValueOrDefault(
            "stripe_payment_intent_id"
        );
        pendingSession.Notes = null;
        _pendingSignupSessionRepo.Update(pendingSession);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Direct signup checkout fulfilled. PendingSessionId={PendingSessionId}, TenantId={TenantId}, SubscriptionId={SubscriptionId}",
            pendingSession.Id,
            subscription.TenantId,
            subscription.Id
        );

        return Result.Success();
    }

    private async Task<Result> CompleteRecoveredDirectSignupAsync(
        PendingSignupSession pendingSession,
        Guid editionId,
        BillingCycle billingCycle,
        Currency currency,
        decimal amountTotal,
        WebhookVerificationResult verification,
        CancellationToken ct
    )
    {
        var encryptedTenantId = pendingSession.TenantId;
        if (string.IsNullOrWhiteSpace(encryptedTenantId))
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session did not have a tenant reference.",
                ct
            );
        }

        var tenantId = _enc.TryDecrypt(encryptedTenantId);
        if (tenantId is null)
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session had an invalid tenant reference.",
                ct
            );
        }

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId.Value, ct);
        if (subscription is null)
        {
            return await _helper.MarkPendingSignupSessionRecoveryPendingAsync(
                pendingSession,
                "Processing pending session had a tenant reference but no active subscription.",
                ct
            );
        }

        if (
            subscription.EditionId != editionId
            || subscription.Currency != currency
            || subscription.Type != _helper.ToSubscriptionType(billingCycle)
        )
        {
            return await _helper.FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session subscription did not match the paid checkout.",
                ct
            );
        }

        subscription.PaymentGateway = PaymentGatewayType.Stripe;
        subscription.GatewayCustomerId = verification.Metadata.GetValueOrDefault(
            "stripe_customer_id"
        );
        subscription.GatewaySubscriptionId = verification.Metadata.GetValueOrDefault(
            "stripe_subscription_id"
        );
        subscription.GatewayCheckoutSessionId = null;
        subscription.Status = SubscriptionStatus.Active;
        subscription.IsActive = true;
        _subscriptionRepo.Update(subscription);

        var sessionMode = verification.Metadata.GetValueOrDefault("stripe_session_mode")
            ?? "subscription";
        if (!string.Equals(sessionMode, "subscription", StringComparison.OrdinalIgnoreCase))
        {
            var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");
            var invoice = await _helper.CreateInvoiceAsync(
                subscription,
                InvoiceStatus.Paid,
                stripeInvoiceId,
                ct,
                gatewayActualTotal: amountTotal
            );
            invoice.PaidAt = DateTime.UtcNow;

            await _helper.CreateTransactionAsync(
                invoice,
                subscription.TenantId,
                TransactionStatus.Succeeded,
                verification,
                ct
            );

            await _publisher.Publish(
                new DomainEventNotification<InvoicePaidEvent>(
                    new InvoicePaidEvent(
                        InvoiceId: invoice.Id,
                        TenantId: subscription.TenantId,
                        Amount: invoice.Total,
                        GatewayTransactionId: verification.Metadata.GetValueOrDefault(
                            "stripe_payment_intent_id"
                        ),
                        InvoiceNumber: invoice.InvoiceNumber
                    )
                ),
                ct
            );
        }
        else
        {
            await _helper.CreateStandaloneTransactionAsync(
                subscription.TenantId,
                TransactionStatus.Succeeded,
                verification,
                ct
            );
        }

        _featureCache.InvalidateTenant(subscription.TenantId);
        await _helper.PublishSubscriptionChangedAsync(subscription, "Active", ct);

        pendingSession.Status = "Completed";
        pendingSession.StripePaymentIntentId = verification.Metadata.GetValueOrDefault(
            "stripe_payment_intent_id"
        );
        pendingSession.Notes = null;
        _pendingSignupSessionRepo.Update(pendingSession);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogCritical(
            "Recovered direct signup checkout from Processing state. PendingSessionId={PendingSessionId}, TenantId={TenantId}, SubscriptionId={SubscriptionId}",
            pendingSession.Id,
            subscription.TenantId,
            subscription.Id
        );

        return Result.Success();
    }
}
