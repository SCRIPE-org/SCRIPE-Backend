

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Abstraction for Stripe Connect operations.
/// Implemented in Infrastructure layer (StripeConnectService).
/// Keeps Application layer free of Stripe SDK dependency.
/// </summary>
public interface IStripeConnectService
{
    /// <summary>Create a Stripe Express Connect account and return its ID.</summary>
    Task<ConnectAccountCreationResult> CreateExpressAccountAsync(
        Guid tenantId,
        int payoutDelayDays,
        CancellationToken ct = default
    );

    /// <summary>Generate an onboarding link for the given Stripe account.</summary>
    Task<string> CreateOnboardingLinkAsync(
        string stripeAccountId,
        CancellationToken ct = default
    );

    /// <summary>Generate a login link for the Stripe Express dashboard.</summary>
    Task<string> CreateDashboardLoginLinkAsync(
        string stripeAccountId,
        CancellationToken ct = default
    );

    /// <summary>Verify and parse a Connect webhook event.</summary>
    ConnectWebhookEvent? VerifyAndParseWebhook(
        string json,
        string signature
    );

    /// <summary>Get the configured payout delay in days.</summary>
    int GetPayoutDelayDays();

    /// <summary>Retrieve a Connect account from Stripe to sync local status (e.g., after missed webhooks).</summary>
    Task<ConnectAccountUpdate> RetrieveAccountAsync(
        string stripeAccountId,
        CancellationToken ct = default
    );
}

/// <summary>Result of creating a Connect account via Stripe API.</summary>
/// <summary>
/// Represents the ConnectAccountCreationResult type.
/// </summary>
public record ConnectAccountCreationResult(
    string StripeAccountId,
    string? DefaultCurrency,
    string? Country
);

/// <summary>Parsed webhook event from Stripe Connect.</summary>
/// <summary>
/// Represents the ConnectWebhookEvent type.
/// </summary>
public record ConnectWebhookEvent(
    string EventId,
    string EventType,
    string? AccountId,
    ConnectAccountUpdate? AccountUpdate,
    ConnectPayoutEvent? PayoutEvent,
    ConnectPaymentIntentEvent? PaymentIntentEvent
);

/// <summary>Data from account.updated webhook.</summary>
/// <summary>
/// Represents the ConnectAccountUpdate type.
/// </summary>
public record ConnectAccountUpdate(
    string StripeAccountId,
    bool ChargesEnabled,
    bool PayoutsEnabled,
    string? DefaultCurrency,
    string? Country,
    string? DisabledReason
);

/// <summary>Data from payout.paid webhook.</summary>
/// <summary>
/// Represents the ConnectPayoutEvent type.
/// </summary>
public record ConnectPayoutEvent(
    string ConnectedAccountId,
    decimal AmountInCents
);

/// <summary>Data from payment_intent.succeeded on a Connected Account â€” used for commission recording.</summary>
/// <summary>
/// Represents the ConnectPaymentIntentEvent type.
/// </summary>
public record ConnectPaymentIntentEvent(
    string ConnectedAccountId,
    string PaymentIntentId,
    decimal AmountInCents,
    decimal ApplicationFeeInCents,
    string Currency,
    Dictionary<string, string> Metadata
);
