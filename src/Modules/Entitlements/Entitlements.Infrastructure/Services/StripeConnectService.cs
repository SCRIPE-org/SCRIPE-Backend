using Entitlements.Application.Abstractions;
using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Infrastructure implementation of IStripeConnectService.
/// Wraps Stripe SDK calls for Connect Express account lifecycle.
///
/// SECURITY COMPLIANCE:
/// - OWASP A07: HMAC-SHA256 webhook signature verification with timestamp tolerance
/// - OWASP A04: No unbounded resource allocation — all inputs size-checked upstream
/// - PCI DSS Req 4.1: All Stripe API calls use TLS (enforced by Stripe SDK)
/// - PCI DSS SAQ-A: No cardholder data ever stored — Stripe handles all PCI scope
/// - ASVS V9.1: TLS for all external service communication
/// </summary>
public sealed class StripeConnectService : IStripeConnectService
{
    private readonly StripeSettings _settings;
    private readonly ILogger<StripeConnectService> _logger;

    public StripeConnectService(
        IOptions<StripeSettings> settings,
        ILogger<StripeConnectService> logger
    )
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<ConnectAccountCreationResult> CreateExpressAccountAsync(
        Guid tenantId,
        int payoutDelayDays,
        CancellationToken ct = default
    )
    {
        // PCI DSS Req 6.5.1: Validate payout delay bounds
        payoutDelayDays = Math.Clamp(payoutDelayDays, 2, 30);

        var accountService = new AccountService();
        var account = await accountService.CreateAsync(new AccountCreateOptions
        {
            Type = "express",
            Settings = new AccountSettingsOptions
            {
                Payouts = new AccountSettingsPayoutsOptions
                {
                    Schedule = new AccountSettingsPayoutsScheduleOptions
                    {
                        DelayDays = payoutDelayDays,
                        Interval = "daily"
                    }
                }
            },
            Metadata = new Dictionary<string, string>
            {
                ["nexora_tenant_id"] = tenantId.ToString(),
                ["platform"] = "nexora"
            }
        }, cancellationToken: ct);

        _logger.LogInformation(
            "Created Stripe Express account {AccountId} for tenant {TenantId}",
            account.Id, tenantId
        );

        return new ConnectAccountCreationResult(
            account.Id,
            account.DefaultCurrency,
            account.Country
        );
    }

    public async Task<string> CreateOnboardingLinkAsync(
        string stripeAccountId,
        CancellationToken ct = default
    )
    {
        // ASVS V5.1: Validate input format before external call
        if (string.IsNullOrWhiteSpace(stripeAccountId) || !stripeAccountId.StartsWith("acct_"))
        {
            throw new ArgumentException("Invalid Stripe account ID format.", nameof(stripeAccountId));
        }

        var linkService = new AccountLinkService();
        var link = await linkService.CreateAsync(new AccountLinkCreateOptions
        {
            Account = stripeAccountId,
            RefreshUrl = _settings.ConnectOnboardingRefreshUrl,
            ReturnUrl = _settings.ConnectOnboardingReturnUrl,
            Type = "account_onboarding"
        }, cancellationToken: ct);

        return link.Url;
    }

    public async Task<string> CreateDashboardLoginLinkAsync(
        string stripeAccountId,
        CancellationToken ct = default
    )
    {
        // ASVS V5.1: Validate input format
        if (string.IsNullOrWhiteSpace(stripeAccountId) || !stripeAccountId.StartsWith("acct_"))
        {
            throw new ArgumentException("Invalid Stripe account ID format.", nameof(stripeAccountId));
        }

        var loginLinkService = new Stripe.AccountLoginLinkService();
        var loginLink = await loginLinkService.CreateAsync(
            stripeAccountId,
            null,
            new RequestOptions(),
            ct
        );

        return loginLink.Url;
    }

    public ConnectWebhookEvent? VerifyAndParseWebhook(string json, string signature)
    {
        // OWASP A07 + PCI DSS Req 6.5.10: HMAC-SHA256 signature verification
        // Stripe's EventUtility.ConstructEvent handles:
        // 1. HMAC-SHA256 signature validation against ConnectWebhookSecret
        // 2. Timestamp tolerance (default 300s = 5 min) — prevents replay attacks
        // 3. Multi-signature support — validates ANY valid signature in the header
        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(
                json,
                signature,
                _settings.ConnectWebhookSecret,
                _settings.WebhookToleranceSeconds, // Configurable tolerance (default 300s)
                throwOnApiVersionMismatch: false
            );
        }
        catch (StripeException ex)
        {
            // OWASP A09: Log signature failures for monitoring (never log payload — PII risk)
            _logger.LogWarning(
                "Invalid Stripe Connect webhook signature: {Message}",
                ex.Message
            );
            return null;
        }

        return stripeEvent.Type switch
        {
            "account.updated" when stripeEvent.Data.Object is Account acct =>
                new ConnectWebhookEvent(
                    stripeEvent.Id,
                    stripeEvent.Type,
                    stripeEvent.Account,
                    new ConnectAccountUpdate(
                        acct.Id,
                        acct.ChargesEnabled,
                        acct.PayoutsEnabled,
                        acct.DefaultCurrency,
                        acct.Country,
                        acct.Requirements?.DisabledReason
                    ),
                    null,
                    null
                ),

            "payout.paid" when stripeEvent.Data.Object is Payout payout =>
                new ConnectWebhookEvent(
                    stripeEvent.Id,
                    stripeEvent.Type,
                    stripeEvent.Account,
                    null,
                    new ConnectPayoutEvent(
                        stripeEvent.Account ?? "",
                        (decimal)payout.Amount
                    ),
                    null
                ),

            // payment_intent.succeeded on a Connected Account — records platform commission
            "payment_intent.succeeded" when stripeEvent.Data.Object is PaymentIntent pi =>
                new ConnectWebhookEvent(
                    stripeEvent.Id,
                    stripeEvent.Type,
                    stripeEvent.Account,
                    null,
                    null,
                    new ConnectPaymentIntentEvent(
                        stripeEvent.Account ?? "",
                        pi.Id,
                        (decimal)pi.AmountReceived,           // gross in cents
                        (decimal)(pi.ApplicationFeeAmount ?? 0), // our fee in cents
                        pi.Currency ?? "usd"
                    )
                ),

            _ => new ConnectWebhookEvent(
                stripeEvent.Id,
                stripeEvent.Type,
                stripeEvent.Account,
                null,
                null,
                null
            )
        };
    }

    public decimal GetDefaultCommissionRate() => _settings.DefaultCommissionRate;

    public int GetPayoutDelayDays() => _settings.PayoutDelayDays;
}
