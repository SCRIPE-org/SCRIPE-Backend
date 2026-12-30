// FILE-EXCEPTION: file length
using System;
using System.Globalization;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Events;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Commands.Billing.ProcessStripeWebhook.SubHandlers;

// ── 1. checkout.session.async_payment_failed ─────────────────────────────────

/// <summary>
/// Command payload record used to execute state changes for process checkout async payment failed command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessCheckoutAsyncPaymentFailedCommand(
    WebhookVerificationResult Verification
) : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessCheckoutAsyncPaymentFailed"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessCheckoutAsyncPaymentFailedCommandHandler
    : IRequestHandler<ProcessCheckoutAsyncPaymentFailedCommand, Result>
{
    private readonly IPendingSignupSessionRepository _pendingSignupSessionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IStripeWebhookHelper _helper;
    private readonly ILogger<ProcessCheckoutAsyncPaymentFailedCommandHandler> _logger;

    public ProcessCheckoutAsyncPaymentFailedCommandHandler(
        IPendingSignupSessionRepository pendingSignupSessionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IStripeWebhookHelper helper,
        ILogger<ProcessCheckoutAsyncPaymentFailedCommandHandler> logger
    )
    {
        _pendingSignupSessionRepo = pendingSignupSessionRepo;
        _unitOfWork = unitOfWork;
        _helper = helper;
        _logger = logger;
    }

    public async Task<Result> Handle(
        ProcessCheckoutAsyncPaymentFailedCommand request,
        CancellationToken ct
    )
    {
        var verification = request.Verification;
        if (!_helper.TryGetPendingSignupSessionId(verification, out var pendingSessionId))
            return Result.Success();

        var pendingSession = await _pendingSignupSessionRepo.GetByIdAsync(pendingSessionId, ct);
        if (
            pendingSession is null
            || string.Equals(pendingSession.Status, "Completed", StringComparison.OrdinalIgnoreCase)
        )
            return Result.Success();

        pendingSession.Status = "Failed";
        pendingSession.Notes = "Stripe asynchronous payment failed.";
        _pendingSignupSessionRepo.Update(pendingSession);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogWarning(
            "Direct signup async payment failed. PendingSessionId={PendingSessionId}",
            pendingSessionId
        );

        return Result.Success();
    }
}

// ── 2. checkout.session.expired ───────────────────────────────────────────────

/// <summary>
/// Command payload record used to execute state changes for process checkout expired command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessCheckoutExpiredCommand(WebhookVerificationResult Verification)
    : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessCheckoutExpired"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessCheckoutExpiredCommandHandler
    : IRequestHandler<ProcessCheckoutExpiredCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IPendingSignupSessionRepository _pendingSignupSessionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;
    private readonly IStripeWebhookHelper _helper;
    private readonly ILogger<ProcessCheckoutExpiredCommandHandler> _logger;

    public ProcessCheckoutExpiredCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IPendingSignupSessionRepository pendingSignupSessionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        IStripeWebhookHelper helper,
        ILogger<ProcessCheckoutExpiredCommandHandler> logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _pendingSignupSessionRepo = pendingSignupSessionRepo;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _helper = helper;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessCheckoutExpiredCommand request, CancellationToken ct)
    {
        var verification = request.Verification;
        var expiredSessionId = verification.Metadata.GetValueOrDefault(
            "stripe_checkout_session_id"
        );
        if (string.IsNullOrEmpty(expiredSessionId))
            return Result.Success();

        if (_helper.TryGetPendingSignupSessionId(verification, out var pendingSessionId))
        {
            var pendingSession = await _pendingSignupSessionRepo.GetByIdAsync(pendingSessionId, ct);
            if (
                pendingSession != null
                && !string.Equals(
                    pendingSession.Status,
                    "Completed",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                pendingSession.Status = "Expired";
                pendingSession.Notes = "Stripe checkout session expired before payment completion.";
                _pendingSignupSessionRepo.Update(pendingSession);
                await _unitOfWork.SaveChangesAsync(ct);
            }

            _logger.LogInformation(
                "Direct signup checkout expired. PendingSessionId={PendingSessionId}, StripeSessionId={StripeSessionId}",
                pendingSessionId,
                expiredSessionId
            );

            return Result.Success();
        }

        var stripePrefix = "scripe"; // default metric prefix
        var subscriptionKey = StripeMetadataKeys.SubscriptionId(stripePrefix);
        if (
            verification.Metadata.TryGetValue(subscriptionKey, out var subIdStr)
            && Guid.TryParse(subIdStr, out var subscriptionId)
        )
        {
            var subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);
            if (
                subscription != null
                && subscription.Status == SubscriptionStatus.PendingPayment
                && string.Equals(
                    subscription.GatewayCheckoutSessionId,
                    expiredSessionId,
                    StringComparison.Ordinal
                )
            )
            {
                subscription.GatewayCheckoutSessionId = null;
                await _unitOfWork.SaveChangesAsync(ct);
            }
        }

        await _publisher.Publish(new SignupCheckoutExpiredEvent(expiredSessionId), ct);

        _logger.LogInformation(
            "checkout.session.expired processed for session {SessionId}",
            expiredSessionId
        );

        return Result.Success();
    }
}

// ── 3. invoice.paid ───────────────────────────────────────────────────────────

/// <summary>
/// Command payload record used to execute state changes for process invoice paid command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessInvoicePaidCommand(WebhookVerificationResult Verification) : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessInvoicePaid"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessInvoicePaidCommandHandler
    : IRequestHandler<ProcessInvoicePaidCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IStripeWebhookHelper _helper;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;
    private readonly IFeatureCache _featureCache;
    private readonly ILogger<ProcessInvoicePaidCommandHandler> _logger;

    public ProcessInvoicePaidCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IStripeWebhookHelper helper,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        IFeatureCache featureCache,
        ILogger<ProcessInvoicePaidCommandHandler> logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _helper = helper;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _featureCache = featureCache;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessInvoicePaidCommand request, CancellationToken ct)
    {
        var verification = request.Verification;
        var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id")
            ?? verification.EventId;

        var existing = await _invoiceRepo.GetByStripeInvoiceIdAsync(stripeInvoiceId, ct);
        if (existing != null)
        {
            _logger.LogInformation(
                "invoice.paid for Stripe invoice {StripeInvoiceId} already processed, skipping",
                stripeInvoiceId
            );
            return Result.Success();
        }

        TenantSubscription? subscription = null;
        if (
            verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId)
            && !string.IsNullOrEmpty(stripeSubId)
        )
        {
            subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
        }

        if (subscription == null)
        {
            _logger.LogWarning(
                "No subscription found for invoice.paid (EventId: {EventId})",
                verification.EventId
            );
            return Result.Success();
        }

        var wasPastDue = subscription.Status == SubscriptionStatus.PastDue;

        if (wasPastDue)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.GracePeriodEndsAt = null;
            _logger.LogInformation(
                "Subscription {SubscriptionId} restored from PastDue → Active after payment (Tenant: {TenantId})",
                subscription.Id,
                subscription.TenantId
            );
        }

        decimal? stripeAmountPaid = null;
        if (
            verification.Metadata.TryGetValue("amount_paid", out var amountPaidValue)
            && decimal.TryParse(amountPaidValue, out var parsedAmountPaid)
        )
        {
            stripeAmountPaid = parsedAmountPaid;
        }

        var invoice = await _helper.CreateInvoiceAsync(
            subscription,
            InvoiceStatus.Paid,
            stripeInvoiceId,
            ct,
            stripeAmountPaid
        );
        invoice.PaidAt = DateTime.UtcNow;

        await _helper.CreateTransactionAsync(
            invoice,
            subscription.TenantId,
            TransactionStatus.Succeeded,
            verification,
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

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

        if (wasPastDue)
        {
            _featureCache.InvalidateTenant(subscription.TenantId);
            await _helper.PublishSubscriptionChangedAsync(subscription, "Active", ct);
        }

        return Result.Success();
    }
}

// ── 4. invoice.payment_failed ─────────────────────────────────────────────────

/// <summary>
/// Command payload record used to execute state changes for process payment failed command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessPaymentFailedCommand(WebhookVerificationResult Verification) : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessPaymentFailed"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessPaymentFailedCommandHandler
    : IRequestHandler<ProcessPaymentFailedCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IStripeWebhookHelper _helper;
    private readonly IEditionRepository _editionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILogger<ProcessPaymentFailedCommandHandler> _logger;

    public ProcessPaymentFailedCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IStripeWebhookHelper helper,
        IEditionRepository editionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILogger<ProcessPaymentFailedCommandHandler> _logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _helper = helper;
        _editionRepo = editionRepo;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        this._logger = _logger;
    }

    public async Task<Result> Handle(ProcessPaymentFailedCommand request, CancellationToken ct)
    {
        var verification = request.Verification;
        TenantSubscription? subscription = null;
        if (
            verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId)
            && !string.IsNullOrEmpty(stripeSubId)
        )
        {
            subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
        }

        if (subscription == null)
        {
            _logger.LogWarning(
                "No subscription found for invoice.payment_failed (EventId: {EventId})",
                verification.EventId
            );
            return Result.Success();
        }

        var existingTransaction = await _invoiceRepo.GetByStripeInvoiceIdAsync(
            verification.Metadata.GetValueOrDefault("stripe_invoice_id") ?? verification.EventId,
            ct
        );
        if (existingTransaction != null)
        {
            _logger.LogInformation(
                "Duplicate invoice.payment_failed event skipped (EventId: {EventId})",
                verification.EventId
            );
            return Result.Success();
        }

        var stripeInvoiceId = verification.Metadata.GetValueOrDefault("stripe_invoice_id");
        var invoice = await _helper.CreateInvoiceAsync(
            subscription,
            InvoiceStatus.Pending,
            stripeInvoiceId,
            ct
        );

        var failureReason = verification.Metadata.GetValueOrDefault("failure_reason")
            ?? "Payment failed";
        await _helper.CreateTransactionAsync(
            invoice,
            subscription.TenantId,
            TransactionStatus.Failed,
            verification,
            ct,
            failureReason
        );

        if (subscription.Status == SubscriptionStatus.Active)
        {
            subscription.Status = SubscriptionStatus.PastDue;

            var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
            var graceDays = edition?.GracePeriodDays ?? 7;
            subscription.GracePeriodEndsAt = DateTime.UtcNow.AddDays(graceDays);

            _logger.LogWarning(
                "Subscription {SubscriptionId} → PastDue (Tenant: {TenantId}, Grace: {GraceDays}d until: {GraceEnd})",
                subscription.Id,
                subscription.TenantId,
                graceDays,
                subscription.GracePeriodEndsAt
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(subscription.TenantId);

        await _helper.SendPaymentFailedEmailAsync(subscription, failureReason, ct);

        return Result.Success();
    }
}

// ── 5. customer.subscription.deleted ──────────────────────────────────────────

/// <summary>
/// Command payload record used to execute state changes for process subscription deleted command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessSubscriptionDeletedCommand(WebhookVerificationResult Verification)
    : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessSubscriptionDeleted"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessSubscriptionDeletedCommandHandler
    : IRequestHandler<ProcessSubscriptionDeletedCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IStripeWebhookHelper _helper;
    private readonly IFeatureCache _featureCache;
    private readonly ILogger<ProcessSubscriptionDeletedCommandHandler> _logger;

    public ProcessSubscriptionDeletedCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IStripeWebhookHelper helper,
        IFeatureCache featureCache,
        ILogger<ProcessSubscriptionDeletedCommandHandler> logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _unitOfWork = unitOfWork;
        _helper = helper;
        _featureCache = featureCache;
        _logger = logger;
    }

    public async Task<Result> Handle(
        ProcessSubscriptionDeletedCommand request,
        CancellationToken ct
    )
    {
        var verification = request.Verification;
        if (
            !verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId)
            || string.IsNullOrEmpty(stripeSubId)
        )
            return Result.Success();

        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
        if (subscription == null || subscription.Status == SubscriptionStatus.Canceled)
            return Result.Success();

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.IsActive = false;
        subscription.EndDate = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Subscription {SubscriptionId} canceled via Stripe webhook (Tenant: {TenantId})",
            subscription.Id,
            subscription.TenantId
        );

        _featureCache.InvalidateTenant(subscription.TenantId);
        await _helper.PublishSubscriptionChangedAsync(subscription, "Canceled", ct);

        return Result.Success();
    }
}

// ── 6. customer.subscription.updated ──────────────────────────────────────────

/// <summary>
/// Command payload record used to execute state changes for process subscription updated command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessSubscriptionUpdatedCommand(WebhookVerificationResult Verification)
    : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessSubscriptionUpdated"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessSubscriptionUpdatedCommandHandler
    : IRequestHandler<ProcessSubscriptionUpdatedCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IStripeWebhookHelper _helper;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILogger<ProcessSubscriptionUpdatedCommandHandler> _logger;

    public ProcessSubscriptionUpdatedCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IPaymentTransactionRepository transactionRepo,
        IStripeWebhookHelper helper,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILogger<ProcessSubscriptionUpdatedCommandHandler> logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _transactionRepo = transactionRepo;
        _helper = helper;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _logger = logger;
    }

    public async Task<Result> Handle(
        ProcessSubscriptionUpdatedCommand request,
        CancellationToken ct
    )
    {
        var verification = request.Verification;
        var existingTx = await _transactionRepo.GetByGatewayTransactionIdAsync(
            verification.EventId,
            ct
        );
        if (existingTx != null)
        {
            _logger.LogInformation(
                "Duplicate subscription.updated event {EventId}, skipping",
                verification.EventId
            );
            return Result.Success();
        }

        if (
            !verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId)
            || string.IsNullOrEmpty(stripeSubId)
        )
        {
            _logger.LogWarning(
                "subscription.updated: no stripe_subscription_id in metadata, skipping"
            );
            return Result.Success();
        }

        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
        if (subscription == null)
        {
            _logger.LogWarning(
                "subscription.updated: No local subscription found for Stripe sub {StripeSubId}",
                stripeSubId
            );
            return Result.Success();
        }

        var stripeStatus = verification.Metadata.GetValueOrDefault("stripe_status", "");

        var previousStatus = subscription.Status;
        var statusChanged = false;

        switch (stripeStatus.ToLowerInvariant())
        {
            case "past_due":
                if (subscription.Status != SubscriptionStatus.PastDue)
                {
                    subscription.Status = SubscriptionStatus.PastDue;
                    subscription.IsActive = true;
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
                if (
                    subscription.Status
                    is SubscriptionStatus.PastDue
                        or SubscriptionStatus.Suspended
                )
                {
                    subscription.Status = SubscriptionStatus.Active;
                    subscription.IsActive = true;
                    statusChanged = true;
                }
                else if (subscription.Status == SubscriptionStatus.Trialing)
                {
                    subscription.Status = SubscriptionStatus.Active;
                    subscription.IsActive = true;
                    subscription.TrialEndsAt = null;
                    statusChanged = true;
                    _logger.LogInformation(
                        "Subscription {SubId} trial converted to Active (Tenant: {TenantId})",
                        subscription.Id,
                        subscription.TenantId
                    );
                }
                break;

            case "trialing":
                if (subscription.Status == SubscriptionStatus.PendingPayment)
                {
                    subscription.Status = SubscriptionStatus.Trialing;
                    subscription.IsActive = true;
                    statusChanged = true;
                }
                break;

            case "canceling":
                _logger.LogInformation(
                    "Subscription {SubId} set to cancel at period end",
                    subscription.Id
                );
                break;

            default:
                _logger.LogDebug(
                    "subscription.updated: Unhandled Stripe status '{Status}' for sub {SubId}",
                    stripeStatus,
                    subscription.Id
                );
                break;
        }

        if (statusChanged)
        {
            await _unitOfWork.SaveChangesAsync(ct);
            _featureCache.InvalidateTenant(subscription.TenantId);

            _logger.LogInformation(
                "Subscription {SubId} status synced: {OldStatus} → {NewStatus}",
                subscription.Id,
                previousStatus,
                subscription.Status
            );

            if (subscription.Status is SubscriptionStatus.Suspended or SubscriptionStatus.PastDue)
            {
                await _helper.PublishSubscriptionChangedAsync(
                    subscription,
                    subscription.Status.ToString(),
                    ct
                );
            }
        }

        return Result.Success();
    }
}

// ── 7. customer.subscription.trial_will_end ───────────────────────────────────

/// <summary>
/// Command payload record used to execute state changes for process trial will end command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessTrialWillEndCommand(WebhookVerificationResult Verification) : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessTrialWillEnd"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessTrialWillEndCommandHandler
    : IRequestHandler<ProcessTrialWillEndCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IDunningNotificationRepository _dunningRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ITenantUserEmailResolver _contactResolver;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IEmailSender _emailSender;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILogger<ProcessTrialWillEndCommandHandler> _logger;

    public ProcessTrialWillEndCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IDunningNotificationRepository dunningRepo,
        ITenantInfoResolver tenantInfoResolver,
        ITenantUserEmailResolver contactResolver,
        ITenantUrlResolver urlResolver,
        IEmailSender emailSender,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger<ProcessTrialWillEndCommandHandler> logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _dunningRepo = dunningRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _contactResolver = contactResolver;
        _urlResolver = urlResolver;
        _emailSender = emailSender;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessTrialWillEndCommand request, CancellationToken ct)
    {
        var verification = request.Verification;
        if (
            !verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId)
            || string.IsNullOrEmpty(stripeSubId)
        )
            return Result.Success();

        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
        if (subscription == null)
        {
            _logger.LogWarning(
                "trial_will_end: no local subscription for Stripe sub {StripeSubId}",
                stripeSubId
            );
            return Result.Success();
        }

        var alreadySent = await _dunningRepo.ExistsAsync(subscription.Id, "TrialWillEnd", ct);
        if (alreadySent)
            return Result.Success();

        try
        {
            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(subscription.TenantId, ct);
            var contact = await _contactResolver.ResolveAsync(subscription.TenantId, ct);
            if (tenantInfo == null || contact == null || string.IsNullOrWhiteSpace(contact.Email))
                return Result.Success();

            var editionName = subscription.Edition?.DisplayNameEn
                ?? subscription.Edition?.Name
                ?? "Your Plan";
            var chargeDate = subscription.TrialEndsAt ?? DateTime.UtcNow.AddDays(3);
            var cycleLabel = subscription.Type == SubscriptionType.Yearly ? "year" : "month";
            var price = $"{subscription.TotalAmount:N2} {subscription.Currency}";
            var billingUrl = await _urlResolver.GetTenantUrlAsync(
                subscription.TenantId,
                tenantInfo.Code,
                "entitlements/billing-hub",
                ct
            );

            var safeContactName = Html(contact.DisplayName);
            var safeTenantName = Html(tenantInfo.Name);
            var safeEditionName = Html(editionName);

            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var content =
                P($"Hi {Strong(safeContactName)},")
                + P(
                    $"Your free trial of {Em(safeEditionName)} for {Strong(safeTenantName)} ends in 3 days."
                )
                + Card(
                    Rows(
                        Row("First charge", $"{price} / {cycleLabel}"),
                        Row(
                            "Charge date",
                            chargeDate.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture),
                            isLast: true
                        )
                    ),
                    "What happens next"
                )
                + P(
                    "If you keep your subscription, no action is needed — everything continues seamlessly."
                )
                + Button(billingUrl, "Manage subscription →")
                + Muted("You can cancel anytime before the charge date and you won't be billed.");

            var body = Page(
                "Your trial ends in 3 days",
                $"Then {price}/{cycleLabel} — cancel anytime before",
                content,
                logoUrl,
                preheader: $"Your {safeEditionName} trial ends {chargeDate:MMMM d} — then {price}/{cycleLabel}."
            );

            await _emailSender
                .ForRole(EmailSenderRole.Billing)
                .SendEmailAsync(
                    contact.Email,
                    $"Your {editionName} trial ends in 3 days",
                    body,
                    ct
                );

            await _dunningRepo.AddAsync(
                new DunningNotification
                {
                    Id = Guid.NewGuid(),
                    SubscriptionId = subscription.Id,
                    TenantId = subscription.TenantId,
                    Stage = "TrialWillEnd",
                    SentAt = DateTime.UtcNow,
                    SentToEmail = contact.Email,
                },
                ct
            );
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Trial-will-end reminder sent for Subscription {SubId} (Tenant: {TenantId})",
                subscription.Id,
                subscription.TenantId
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send trial-will-end reminder for Stripe sub {StripeSubId}",
                stripeSubId
            );
        }

        return Result.Success();
    }

    private static string Html(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;
}

// ── 8. charge.refunded ────────────────────────────────────────────────────────

/// <summary>
/// Command payload record used to execute state changes for process charge refunded command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessChargeRefundedCommand(WebhookVerificationResult Verification)
    : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessChargeRefunded"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessChargeRefundedCommandHandler
    : IRequestHandler<ProcessChargeRefundedCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILogger<ProcessChargeRefundedCommandHandler> _logger;

    public ProcessChargeRefundedCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IPaymentTransactionRepository transactionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger<ProcessChargeRefundedCommandHandler> logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _transactionRepo = transactionRepo;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result> Handle(ProcessChargeRefundedCommand request, CancellationToken ct)
    {
        var verification = request.Verification;
        var existingTx = await _transactionRepo.GetByGatewayTransactionIdAsync(
            verification.EventId,
            ct
        );
        if (existingTx != null)
        {
            _logger.LogInformation(
                "Duplicate charge.refunded event skipped (EventId: {EventId})",
                verification.EventId
            );
            return Result.Success();
        }

        TenantSubscription? subscription = null;
        if (
            verification.Metadata.TryGetValue("stripe_subscription_id", out var stripeSubId)
            && !string.IsNullOrEmpty(stripeSubId)
        )
        {
            subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(stripeSubId, ct);
        }

        var refundAmount = 0m;
        if (
            verification.Metadata.TryGetValue("amount_refunded", out var amountStr)
            && decimal.TryParse(amountStr, out var parsedAmount)
        )
        {
            refundAmount = parsedAmount;
        }

        var tenantId = subscription?.TenantId ?? Guid.Empty;
        var currencyStr = verification.Metadata.GetValueOrDefault("currency") ?? "usd";
        _ = Enum.TryParse<Currency>(currencyStr, ignoreCase: true, out var parsedCurrency);
        if (parsedCurrency == 0)
            parsedCurrency = Currency.USD;
        var gatewayTransactionId = StripeWebhookTransactionIds.Resolve(verification);
        if (
            await _transactionRepo.GetByGatewayTransactionIdAsync(gatewayTransactionId, ct)
            is not null
        )
            return Result.Success();

        var tx = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            InvoiceId = null,
            TenantId = tenantId,
            Gateway = PaymentGatewayType.Stripe,
            GatewayTransactionId = gatewayTransactionId,
            GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id"),
            Amount = -refundAmount,
            Currency = parsedCurrency,
            Status = TransactionStatus.Refunded,
            FailureReason = null,
            GatewayResponse = StripeWebhookAuditSummary.Build(
                verification,
                ("refund_amount", StripeWebhookAuditSummary.Decimal(refundAmount))
            ),
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(tx, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "charge.refunded processed: {Amount} refunded (Tenant: {TenantId}, EventId: {EventId})",
            refundAmount,
            tenantId,
            verification.EventId
        );

        return Result.Success();
    }
}

// ── 9. payment_intent.succeeded ────────────────────────────────────────────────

/// <summary>
/// Command payload record used to execute state changes for process payment intent succeeded command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Stripe webhook event handler with deduplication and state verification"
)]
public sealed record ProcessPaymentIntentSucceededCommand(WebhookVerificationResult Verification)
    : ICommand;

/// <summary>
/// Executes the business operations for processing the <see cref="ProcessPaymentIntentSucceeded"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ProcessPaymentIntentSucceededCommandHandler
    : IRequestHandler<ProcessPaymentIntentSucceededCommand, Result>
{
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly ICustomerAccountSubscriptionRepository _userSubRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;
    private readonly IIdEncryptionService _enc;
    private readonly ILogger<ProcessPaymentIntentSucceededCommandHandler> _logger;

    public ProcessPaymentIntentSucceededCommandHandler(
        IPaymentTransactionRepository transactionRepo,
        ICustomerAccountSubscriptionRepository userSubRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        IIdEncryptionService enc,
        ILogger<ProcessPaymentIntentSucceededCommandHandler> logger
    )
    {
        _transactionRepo = transactionRepo;
        _userSubRepo = userSubRepo;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _enc = enc;
        _logger = logger;
    }

    public async Task<Result> Handle(
        ProcessPaymentIntentSucceededCommand request,
        CancellationToken ct
    )
    {
        var verification = request.Verification;
        var existingTx = await _transactionRepo.GetByGatewayTransactionIdAsync(
            verification.EventId,
            ct
        );
        if (existingTx != null)
        {
            _logger.LogInformation(
                "Duplicate payment_intent.succeeded event skipped (EventId: {EventId})",
                verification.EventId
            );
            return Result.Success();
        }

        var amount = 0m;
        if (
            verification.Metadata.TryGetValue("amount_received", out var amountReceivedValue)
            && decimal.TryParse(amountReceivedValue, out var parsedAmountReceived)
        )
        {
            amount = parsedAmountReceived;
        }

        var parsedPiCurrency = Currency.USD;
        var piCurrencyValue = verification.Metadata.GetValueOrDefault("currency") ?? "usd";
        if (
            Enum.TryParse<Currency>(piCurrencyValue, ignoreCase: true, out var parsedPi)
            && parsedPi != 0
        )
            parsedPiCurrency = parsedPi;

        var paymentIntentId = verification.Metadata.GetValueOrDefault("stripe_payment_intent_id")
            ?? "";

        var gatewayTransactionId = StripeWebhookTransactionIds.Resolve(
            verification,
            paymentIntentId
        );
        if (
            await _transactionRepo.GetByGatewayTransactionIdAsync(gatewayTransactionId, ct)
            is not null
        )
            return Result.Success();

        var tx = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            InvoiceId = null,
            TenantId = Guid.Empty,
            Gateway = PaymentGatewayType.Stripe,
            GatewayTransactionId = gatewayTransactionId,
            GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id"),
            Amount = amount,
            Currency = parsedPiCurrency,
            Status = TransactionStatus.Succeeded,
            GatewayResponse = StripeWebhookAuditSummary.Build(
                verification,
                ("payment_intent_id", paymentIntentId),
                ("amount_received", StripeWebhookAuditSummary.Decimal(amount))
            ),
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(tx, ct);

        const string userSubKey = "scr_user_sub_id";
        if (
            verification.Metadata.TryGetValue(userSubKey, out var userSubIdStr)
            && !string.IsNullOrWhiteSpace(userSubIdStr)
        )
        {
            var userSubId = _enc.TryDecrypt(userSubIdStr) ?? Guid.Empty;

            if (userSubId == Guid.Empty && !Guid.TryParse(userSubIdStr, out userSubId))
            {
                _logger.LogWarning(
                    "Failed to decrypt/parse scr_user_sub_id '{EncryptedValue}' — skipping activation",
                    userSubIdStr
                );
                userSubId = Guid.Empty;
            }

            if (userSubId != Guid.Empty)
            {
                var userSub = await _userSubRepo.GetByIdAsync(userSubId, ct);
                if (
                    userSub != null
                    && userSub.Status == CustomerAccountSubscriptionStatus.PendingPayment
                )
                {
                    userSub.Status = CustomerAccountSubscriptionStatus.Active;
                    userSub.PaymentMethod = "stripe_connect";
                    userSub.ExternalPaymentId = !string.IsNullOrEmpty(paymentIntentId)
                        ? paymentIntentId
                        : verification.EventId;
                    userSub.StartedAt = DateTime.UtcNow;

                    var billingCycle = verification.Metadata.GetValueOrDefault(
                        "scripeBillingCycle",
                        "Monthly"
                    );
                    userSub.ExpiresAt = billingCycle.ToLowerInvariant() switch
                    {
                        "monthly" => DateTime.UtcNow.AddMonths(1),
                        "yearly" => DateTime.UtcNow.AddYears(1),
                        "lifetime" => null,
                        _ => DateTime.UtcNow.AddMonths(1),
                    };

                    _userSubRepo.Update(userSub);

                    _logger.LogInformation(
                        "CustomerAccountSubscription {Id} activated for customer account {CustomerAccountId} — PI: {PaymentIntentId}, Cycle: {BillingCycle}",
                        userSub.Id,
                        userSub.CustomerAccountId,
                        paymentIntentId,
                        billingCycle
                    );

                    await _publisher.Publish(
                        new DomainEventNotification<CustomerAccountSubscriptionActivatedByPaymentEvent>(
                            new CustomerAccountSubscriptionActivatedByPaymentEvent(
                                CustomerAccountSubscriptionId: userSub.Id,
                                CustomerAccountId: userSub.CustomerAccountId,
                                TenantId: userSub.TenantId,
                                TenantPlanId: userSub.TenantPlanId,
                                PaymentIntentId: paymentIntentId,
                                AmountPaid: amount,
                                Currency: parsedPiCurrency.ToString(),
                                BillingCycle: billingCycle
                            )
                        ),
                        ct
                    );
                }
                else
                {
                    _logger.LogWarning(
                        "CustomerAccountSubscription {Id} not found or not in PendingPayment status — skipping activation",
                        userSubId
                    );
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "payment_intent.succeeded recorded: {Amount} {Currency} (EventId: {EventId})",
            amount,
            parsedPiCurrency,
            verification.EventId
        );

        return Result.Success();
    }
}
