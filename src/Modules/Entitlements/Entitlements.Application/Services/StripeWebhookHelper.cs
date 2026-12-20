// FILE-EXCEPTION: file length
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Events;
using Core.Application.RowLevelSecurity;
using Core.Application.Settings;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessStripeWebhook;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Services;

/// <summary>
/// Defines utility methods and parameters for the Stripe Webhook Helper component within the identity, billing, or system layers.
/// </summary>
public sealed class StripeWebhookHelper : IStripeWebhookHelper
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IEditionPriceRepository _editionPriceRepo;
    private readonly IPendingSignupSessionRepository _pendingSignupSessionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;
    private readonly IFeatureCache _featureCache;
    private readonly IEmailSender _emailSender;
    private readonly ITenantAdminEmailResolver _contactResolver;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IDunningNotificationRepository _dunningRepo;
    private readonly BrandingSettings _branding;
    private readonly ILogger<StripeWebhookHelper> _logger;
    private readonly IFeatureOverrideRepository? _overrideRepo;
    private readonly IFeatureRepository? _featureRepo;
    private readonly IRlsElevationScope? _rlsElevation;

    public StripeWebhookHelper(
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IPaymentTransactionRepository transactionRepo,
        IEditionRepository editionRepo,
        IEditionPriceRepository editionPriceRepo,
        IPendingSignupSessionRepository pendingSignupSessionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        IFeatureCache featureCache,
        IEmailSender emailSender,
        ITenantAdminEmailResolver contactResolver,
        ITenantInfoResolver tenantInfoResolver,
        ITenantUrlResolver urlResolver,
        IDunningNotificationRepository dunningRepo,
        IOptions<BrandingSettings> branding,
        ILogger<StripeWebhookHelper> logger,
        IFeatureOverrideRepository? overrideRepo = null,
        IFeatureRepository? featureRepo = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _transactionRepo = transactionRepo;
        _editionRepo = editionRepo;
        _editionPriceRepo = editionPriceRepo;
        _pendingSignupSessionRepo = pendingSignupSessionRepo;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _featureCache = featureCache;
        _emailSender = emailSender;
        _contactResolver = contactResolver;
        _tenantInfoResolver = tenantInfoResolver;
        _urlResolver = urlResolver;
        _dunningRepo = dunningRepo;
        _branding = branding.Value;
        _logger = logger;
        _overrideRepo = overrideRepo;
        _featureRepo = featureRepo;
        _rlsElevation = rlsElevation;
    }

    private IDisposable? BeginWebhookScope(string operation) =>
        _rlsElevation?.Begin(RlsElevationReason.WebhookIngress, operation);

    public async Task<Invoice> CreateInvoiceAsync(
        TenantSubscription subscription,
        InvoiceStatus status,
        string? stripeInvoiceId,
        CancellationToken ct,
        decimal? gatewayActualTotal = null
    )
    {
        using var rlsScope = BeginWebhookScope("StripeWebhookHelper.CreateInvoice");
        if (!string.IsNullOrWhiteSpace(stripeInvoiceId))
        {
            var existing = await _invoiceRepo.GetByStripeInvoiceIdAsync(stripeInvoiceId, ct);
            if (existing is not null)
                return existing;
        }

        var seq = await _invoiceRepo.GetNextSequenceNumberAsync(ct);
        var invoiceNumber = $"INV-{DateTime.UtcNow:yyyy}-{seq:D5}";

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
            Total = Math.Max(0m, subTotal - discount),
            Status = status,
            BillingCycle = BillingCycleHelper.ToBillingCycle(subscription.Type),
            StripeInvoiceId = stripeInvoiceId,
            LineItems = new List<InvoiceLineItem>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = subscription.TenantId,
                    Description =
                        $"{subscription.Edition?.Name ?? "Subscription"} — {subscription.Type}",
                    Quantity = 1,
                    UnitPrice = subTotal,
                    Total = subTotal,
                },
            },
        };

        await _invoiceRepo.AddAsync(invoice, ct);
        return invoice;
    }

    public async Task CreateTransactionAsync(
        Invoice invoice,
        Guid tenantId,
        TransactionStatus status,
        WebhookVerificationResult verification,
        CancellationToken ct,
        string? failureReason = null
    )
    {
        using var rlsScope = BeginWebhookScope("StripeWebhookHelper.CreateTransaction");
        var gatewayTransactionId = StripeWebhookTransactionIds.Resolve(verification);
        if (
            await _transactionRepo.GetByGatewayTransactionIdAsync(gatewayTransactionId, ct)
            is not null
        )
            return;

        var tx = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoice.Id,
            TenantId = tenantId,
            Gateway = PaymentGatewayType.Stripe,
            GatewayTransactionId = gatewayTransactionId,
            GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id"),
            Amount = invoice.Total,
            Currency = invoice.Currency,
            Status = status,
            FailureReason = failureReason,
            GatewayResponse = StripeWebhookAuditSummary.Build(verification),
            ProcessedAt = DateTime.UtcNow,
        };

        await _transactionRepo.AddAsync(tx, ct);
    }

    public async Task CreateStandaloneTransactionAsync(
        Guid tenantId,
        TransactionStatus status,
        WebhookVerificationResult verification,
        CancellationToken ct
    )
    {
        using var rlsScope = BeginWebhookScope("StripeWebhookHelper.CreateStandaloneTransaction");
        var gatewayTransactionId = StripeWebhookTransactionIds.Resolve(verification);
        if (
            await _transactionRepo.GetByGatewayTransactionIdAsync(gatewayTransactionId, ct)
            is not null
        )
            return;

        decimal amount = 0m;
        if (verification.Metadata.TryGetValue("amount_total", out var totalStr))
            decimal.TryParse(totalStr, out amount);

        var currencyStr = verification.Metadata.GetValueOrDefault("currency") ?? "usd";
        _ = Enum.TryParse<Currency>(currencyStr, ignoreCase: true, out var parsedCurrency);
        if (parsedCurrency == 0)
            parsedCurrency = Currency.USD;

        await _transactionRepo.AddAsync(
            new PaymentTransaction
            {
                Id = Guid.NewGuid(),
                InvoiceId = null,
                TenantId = tenantId,
                Gateway = PaymentGatewayType.Stripe,
                GatewayTransactionId = gatewayTransactionId,
                GatewayCustomerId = verification.Metadata.GetValueOrDefault("stripe_customer_id"),
                Amount = amount,
                Currency = parsedCurrency,
                Status = status,
                GatewayResponse = StripeWebhookAuditSummary.Build(verification),
                ProcessedAt = DateTime.UtcNow,
            },
            ct
        );
    }

    public async Task SendPaymentFailedEmailAsync(
        TenantSubscription subscription,
        string failureReason,
        CancellationToken ct
    )
    {
        try
        {
            using var rlsScope = BeginWebhookScope("StripeWebhookHelper.SendPaymentFailedEmail");
            var alreadySent = await _dunningRepo.ExistsAsync(subscription.Id, "PaymentFailed", ct);
            if (alreadySent)
                return;

            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(subscription.TenantId, ct);
            if (tenantInfo == null)
                return;

            var contact = await _contactResolver.ResolveAsync(subscription.TenantId, ct);
            if (contact == null || string.IsNullOrWhiteSpace(contact.Email))
                return;

            var adminName = contact.DisplayName;
            var editionName = subscription.Edition?.DisplayNameEn
                ?? subscription.Edition?.Name
                ?? "Your Plan";
            var billingUrl = await _urlResolver.GetTenantUrlAsync(
                subscription.TenantId,
                tenantInfo.Code,
                "entitlements/billing-hub",
                ct
            );

            var graceDays = subscription.GracePeriodEndsAt.HasValue
                ? (int)
                    Math.Ceiling((subscription.GracePeriodEndsAt.Value - DateTime.UtcNow).TotalDays)
                : 7;

            var subject = $"⚠️ Payment Failed — Action Required for {editionName}";
            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var body = BuildPaymentFailedEmailBody(
                adminName,
                tenantInfo.Name,
                editionName,
                failureReason,
                graceDays,
                billingUrl,
                logoUrl
            );

            await _emailSender
                .ForRole(EmailSenderRole.Billing)
                .SendEmailAsync(contact.Email, subject, body, ct);

            await _dunningRepo.AddAsync(
                new DunningNotification
                {
                    Id = Guid.NewGuid(),
                    SubscriptionId = subscription.Id,
                    TenantId = subscription.TenantId,
                    Stage = "PaymentFailed",
                    SentAt = DateTime.UtcNow,
                    SentToEmail = contact.Email,
                },
                ct
            );

            _logger.LogInformation(
                "Sent payment-failed dunning email for Subscription {SubId} (TenantId: {TenantId})",
                subscription.Id,
                subscription.TenantId
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send payment-failed dunning email for Subscription {SubId}",
                subscription.Id
            );
        }
    }

    public async Task PublishSubscriptionChangedAsync(
        TenantSubscription subscription,
        string status,
        CancellationToken ct
    )
    {
        using var rlsScope = BeginWebhookScope("StripeWebhookHelper.PublishSubscriptionChanged");
        if (status is "Canceled" or "Expired")
        {
            var remainingSnapshot =
                await EffectiveFeatureMapBuilder.BuildTenantEffectiveFeaturesAsync(
                    subscription.TenantId,
                    _subscriptionRepo,
                    _editionRepo,
                    _overrideRepo,
                    _featureRepo,
                    ct: ct
                );
            if (remainingSnapshot.BaseEditionId.HasValue)
            {
                await _publisher.Publish(
                    new DomainEventNotification<SubscriptionChangedEvent>(
                        new SubscriptionChangedEvent(
                            TenantId: subscription.TenantId,
                            EditionId: remainingSnapshot.BaseEditionId,
                            EditionName: remainingSnapshot.BaseEditionName,
                            EndDate: remainingSnapshot.BaseEndDate,
                            EffectiveFeatures: remainingSnapshot.EffectiveFeatures,
                            SubscriptionStatus: remainingSnapshot.SubscriptionStatus
                        )
                    ),
                    ct
                );
            }
            else
            {
                await _publisher.Publish(
                    new DomainEventNotification<SubscriptionChangedEvent>(
                        new SubscriptionChangedEvent(
                            TenantId: subscription.TenantId,
                            EditionId: subscription.EditionId,
                            EditionName: null,
                            EndDate: subscription.EndDate,
                            EffectiveFeatures: new Dictionary<string, string>(),
                            SubscriptionStatus: status
                        )
                    ),
                    ct
                );
            }
        }
        else
        {
            var snapshot = await EffectiveFeatureMapBuilder.BuildTenantEffectiveFeaturesAsync(
                subscription.TenantId,
                _subscriptionRepo,
                _editionRepo,
                _overrideRepo,
                _featureRepo,
                fallbackSubscription: subscription,
                ct: ct
            );
            await _publisher.Publish(
                new DomainEventNotification<SubscriptionChangedEvent>(
                    new SubscriptionChangedEvent(
                        TenantId: subscription.TenantId,
                        EditionId: snapshot.BaseEditionId ?? subscription.EditionId,
                        EditionName: snapshot.BaseEditionName,
                        EndDate: snapshot.BaseEndDate ?? subscription.EndDate,
                        EffectiveFeatures: snapshot.EffectiveFeatures,
                        SubscriptionStatus: status
                    )
                ),
                ct
            );
        }

        _logger.LogInformation(
            "Published SubscriptionChangedEvent for Tenant {TenantId} with status {Status}",
            subscription.TenantId,
            status
        );
    }

    public async Task<Result> FailPendingSignupSessionAsync(
        PendingSignupSession pendingSession,
        string reason,
        CancellationToken ct
    )
    {
        using var rlsScope = BeginWebhookScope("StripeWebhookHelper.FailPendingSignupSession");
        pendingSession.Status = "Failed";
        pendingSession.Notes = SanitizeFailure(reason);
        _pendingSignupSessionRepo.Update(pendingSession);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogError(
            "Direct signup checkout fulfillment failed. PendingSessionId={PendingSessionId}, Reason={Reason}",
            pendingSession.Id,
            pendingSession.Notes
        );

        return Error.Problem(
            "Billing.DirectCheckoutFulfillmentFailed",
            "Direct signup checkout fulfillment failed and requires review."
        );
    }

    public async Task<Result> MarkPendingSignupSessionRecoveryPendingAsync(
        PendingSignupSession pendingSession,
        string reason,
        CancellationToken ct
    )
    {
        using var rlsScope = BeginWebhookScope(
            "StripeWebhookHelper.MarkPendingSignupSessionRecoveryPending"
        );
        pendingSession.Status = "RecoveryPending";
        pendingSession.Notes = SanitizeFailure(reason);
        _pendingSignupSessionRepo.Update(pendingSession);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogCritical(
            "Direct signup checkout fulfillment is recoverable and pending retry. PendingSessionId={PendingSessionId}, Reason={Reason}",
            pendingSession.Id,
            pendingSession.Notes
        );

        return Error.Problem(
            "Billing.DirectCheckoutRecoveryPending",
            "Direct signup checkout fulfillment is pending retry."
        );
    }

    public async Task<Result> CompleteRecoveredDirectSignupAsync(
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
            return await FailPendingSignupSessionAsync(
                pendingSession,
                "Processing pending session did not have a tenant reference.",
                ct
            );
        }

        return Result.Failure(
            Error.Problem(
                "Billing.RecoveryNotAvailable",
                "Direct signup recovery features are now dispatched to subhandlers. Please check logs."
            )
        );
    }

    public bool IsDirectSignupCheckout(WebhookVerificationResult verification)
    {
        var flowKey = StripeMetadataKeys.CheckoutFlow(_branding.MetricsPrefix);
        return string.Equals(
                verification.Metadata.GetValueOrDefault(flowKey),
                StripeMetadataKeys.DirectSignupFlow,
                StringComparison.OrdinalIgnoreCase
            ) || TryGetPendingSignupSessionId(verification, out _);
    }

    public bool TryGetPendingSignupSessionId(
        WebhookVerificationResult verification,
        out Guid pendingSessionId
    )
    {
        pendingSessionId = Guid.Empty;

        var raw = GetMetadataValue(
            verification,
            StripeMetadataKeys.PendingSignupSessionId(_branding.MetricsPrefix),
            "pendingSessionId",
            "pending_session_id"
        );

        return Guid.TryParse(raw, out pendingSessionId);
    }

    public string? GetMetadataValue(
        WebhookVerificationResult verification,
        string key,
        params string[] fallbacks
    )
    {
        if (
            verification.Metadata.TryGetValue(key, out var value)
            && !string.IsNullOrWhiteSpace(value)
        )
            return value;

        foreach (var fallback in fallbacks)
        {
            if (
                verification.Metadata.TryGetValue(fallback, out value)
                && !string.IsNullOrWhiteSpace(value)
            )
                return value;
        }

        return null;
    }

    public bool IsPaidCheckoutSession(WebhookVerificationResult verification)
    {
        var status = verification.Metadata.GetValueOrDefault("stripe_payment_status");
        return string.Equals(status, "paid", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "no_payment_required", StringComparison.OrdinalIgnoreCase);
    }

    public bool IsExpiredForStripeEvent(
        PendingSignupSession pendingSession,
        WebhookVerificationResult verification
    )
    {
        var rawEventCreated = verification.Metadata.GetValueOrDefault("stripe_event_created_utc");
        if (
            DateTime.TryParse(
                rawEventCreated,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var eventCreatedUtc
            )
        )
        {
            return eventCreatedUtc > pendingSession.ExpiresAt;
        }

        return DateTime.UtcNow > pendingSession.ExpiresAt;
    }

    public decimal? TryReadAmountTotal(WebhookVerificationResult verification)
    {
        var rawAmount = verification.Metadata.GetValueOrDefault("amount_total");
        return decimal.TryParse(
            rawAmount,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var amount
        )
            ? amount
            : null;
    }

    public string ResolveTenantName(PendingSignupSession pendingSession)
    {
        var name = string.IsNullOrWhiteSpace(pendingSession.CompanyName)
            ? pendingSession.ContactEmail.Split('@')[0]
            : pendingSession.CompanyName.Trim();

        return name.Length <= 200 ? name : name[..200];
    }

    public string ResolveDirectSignupCode(Guid pendingSessionId) => $"signup-{pendingSessionId:N}";

    public SubscriptionType ToSubscriptionType(BillingCycle billingCycle) =>
        billingCycle switch
        {
            BillingCycle.Monthly => SubscriptionType.Monthly,
            BillingCycle.Yearly => SubscriptionType.Yearly,
            BillingCycle.Lifetime => SubscriptionType.Lifetime,
            _ => SubscriptionType.Monthly,
        };

    public string SanitizeFailure(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Processing failed.";

        var sanitized = message.Replace("\r", " ").Replace("\n", " ").Trim();

        return sanitized.Length <= 500 ? sanitized : sanitized[..500];
    }

    private static string BuildPaymentFailedEmailBody(
        string adminName,
        string tenantName,
        string editionName,
        string failureReason,
        int graceDays,
        string billingUrl,
        string? logoUrl
    )
    {
        var safeAdminName = Html(adminName);
        var safeTenantName = Html(tenantName);
        var safeEditionName = Html(editionName);
        var safeFailureReason = Html(failureReason);

        var content =
            P($"Hi {Strong(safeAdminName)},")
            + P(
                $"We attempted to charge your payment method for the {Em(safeEditionName)} subscription for {Strong(safeTenantName)}, but the payment was declined."
            )
            + Callout($"<strong>Reason:</strong> {safeFailureReason}", EmailTone.Warning)
            + Card(
                P(
                    $"Your account remains {Strong("fully active")} for the next {Strong($"{graceDays} day(s)")}"
                )
                    + P("We'll automatically retry the payment")
                    + P("If payment fails after the grace period, your account may be downgraded"),
                "What happens next?"
            )
            + Button(billingUrl, "Update Payment Method →")
            + Muted(
                "If you believe this is an error, please check with your bank or contact our support team."
            );

        return Page(
            "Payment failed 💳",
            "We couldn't process your subscription payment",
            content,
            logoUrl,
            preheader: $"Your {safeEditionName} payment was declined — {graceDays} day(s) to fix it."
        );
    }

    private static string Html(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;
}
