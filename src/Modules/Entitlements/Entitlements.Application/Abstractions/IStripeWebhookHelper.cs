using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling stripe webhook helper actions.
/// </summary>
public interface IStripeWebhookHelper
{
    Task<Invoice> CreateInvoiceAsync(
        TenantSubscription subscription,
        InvoiceStatus status,
        string? stripeInvoiceId,
        CancellationToken ct,
        decimal? gatewayActualTotal = null
    );

    Task CreateTransactionAsync(
        Invoice invoice,
        Guid tenantId,
        TransactionStatus status,
        WebhookVerificationResult verification,
        CancellationToken ct,
        string? failureReason = null
    );

    Task CreateStandaloneTransactionAsync(
        Guid tenantId,
        TransactionStatus status,
        WebhookVerificationResult verification,
        CancellationToken ct
    );

    Task SendPaymentFailedEmailAsync(
        TenantSubscription subscription,
        string failureReason,
        CancellationToken ct
    );

    Task PublishSubscriptionChangedAsync(
        TenantSubscription subscription,
        string status,
        CancellationToken ct
    );

    Task<Result> FailPendingSignupSessionAsync(
        PendingSignupSession pendingSession,
        string reason,
        CancellationToken ct
    );

    Task<Result> MarkPendingSignupSessionRecoveryPendingAsync(
        PendingSignupSession pendingSession,
        string reason,
        CancellationToken ct
    );

    Task<Result> CompleteRecoveredDirectSignupAsync(
        PendingSignupSession pendingSession,
        Guid editionId,
        BillingCycle billingCycle,
        Currency currency,
        decimal amountTotal,
        WebhookVerificationResult verification,
        CancellationToken ct
    );

    bool IsDirectSignupCheckout(WebhookVerificationResult verification);

    bool TryGetPendingSignupSessionId(
        WebhookVerificationResult verification,
        out Guid pendingSessionId
    );

    string? GetMetadataValue(
        WebhookVerificationResult verification,
        string key,
        params string[] fallbacks
    );

    bool IsPaidCheckoutSession(WebhookVerificationResult verification);

    bool IsExpiredForStripeEvent(
        PendingSignupSession pendingSession,
        WebhookVerificationResult verification
    );

    decimal? TryReadAmountTotal(WebhookVerificationResult verification);

    string ResolveTenantName(PendingSignupSession pendingSession);

    string ResolveDirectSignupCode(Guid pendingSessionId);

    SubscriptionType ToSubscriptionType(BillingCycle billingCycle);

    string SanitizeFailure(string? message);
}
