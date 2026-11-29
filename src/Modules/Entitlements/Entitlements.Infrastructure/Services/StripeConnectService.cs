// FILE-EXCEPTION: file length

using Core.Application.Settings;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Constants;
using Entitlements.Application.Exceptions;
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
public sealed partial class StripeConnectService : IStripeConnectService
{
    private readonly StripeSettings _settings;
    private readonly BrandingSettings _branding;
    private readonly ILogger<StripeConnectService> _logger;

    public StripeConnectService(
        IOptions<StripeSettings> settings,
        IOptions<BrandingSettings> branding,
        ILogger<StripeConnectService> logger
    )
    {
        _settings = settings.Value;
        _branding = branding.Value;
        _logger = logger;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Created Stripe Express account {AccountId} for tenant {TenantId}"
    )]
    private partial void LogCreatedExpressAccount(string accountId, Guid tenantId);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Stripe API error creating Connect account for Tenant {TenantId}: {Code} — {Message}"
    )]
    private partial void LogCreateAccountError(
        Exception ex,
        Guid tenantId,
        string? code,
        string message
    );

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Stripe API error creating onboarding link for {AccountId}: {Message}"
    )]
    private partial void LogCreateOnboardingLinkError(
        Exception ex,
        string accountId,
        string message
    );

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Stripe API error creating dashboard login link for {AccountId}: {Message}"
    )]
    private partial void LogCreateDashboardLoginLinkError(
        Exception ex,
        string accountId,
        string message
    );

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "No Stripe webhook secrets configured. Set Stripe:ConnectWebhookSecret in appsettings.json."
    )]
    private partial void LogNoWebhookSecrets();

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Connect webhook signature verified using {SecretName}"
    )]
    private partial void LogWebhookSignatureVerified(string secretName);

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Connect webhook signature check with {SecretName} failed: {Message}"
    )]
    private partial void LogWebhookSignatureCheckFailed(string secretName, string message);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Invalid Stripe Connect webhook signature: No configured secret matched. Tried {Count} secret(s). Ensure Stripe:ConnectWebhookSecret in appsettings.json matches the whsec_ shown by `stripe listen`."
    )]
    private partial void LogInvalidWebhookSignature(int count);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Failed to retrieve Stripe account {AccountId}: {Message}"
    )]
    private partial void LogRetrieveAccountError(Exception ex, string accountId, string message);

    public async Task<ConnectAccountCreationResult> CreateExpressAccountAsync(
        Guid tenantId,
        int payoutDelayDays,
        CancellationToken ct = default
    )
    {
        // PCI DSS Req 6.5.1: Validate payout delay bounds
        payoutDelayDays = Math.Clamp(payoutDelayDays, 2, 30);

        try
        {
            var prefix = _settings.MetadataPrefix;
            var accountService = new AccountService();
            var account = await accountService.CreateAsync(
                new AccountCreateOptions
                {
                    Type = "express",
                    Settings = new AccountSettingsOptions
                    {
                        Payouts = new AccountSettingsPayoutsOptions
                        {
                            Schedule = new AccountSettingsPayoutsScheduleOptions
                            {
                                DelayDays = payoutDelayDays,
                                Interval = "daily",
                            },
                        },
                    },
                    Metadata = new Dictionary<string, string>
                    {
                        [StripeMetadataKeys.TenantId(prefix)] = tenantId.ToString(),
                        [StripeMetadataKeys.PlatformKey] =
                            _branding.PlatformName.ToLowerInvariant(),
                    },
                },
                cancellationToken: ct
            );

            LogCreatedExpressAccount(account.Id, tenantId);

            return new ConnectAccountCreationResult(
                account.Id,
                account.DefaultCurrency,
                account.Country
            );
        }
        catch (StripeException ex)
        {
            LogCreateAccountError(ex, tenantId, ex.StripeError?.Code, ex.Message);
            throw new StripeConnectException(ex.Message, ex.StripeError?.Code, ex);
        }
    }

    public async Task<string> CreateOnboardingLinkAsync(
        string stripeAccountId,
        CancellationToken ct = default
    )
    {
        // ASVS V5.1: Validate input format before external call
        if (
            string.IsNullOrWhiteSpace(stripeAccountId)
            || !stripeAccountId.StartsWith("acct_", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new ArgumentException(
                "Invalid Stripe account ID format.",
                nameof(stripeAccountId)
            );
        }

        try
        {
            var linkService = new AccountLinkService();
            var link = await linkService.CreateAsync(
                new AccountLinkCreateOptions
                {
                    Account = stripeAccountId,
                    RefreshUrl = _settings.ConnectOnboardingRefreshUrl,
                    ReturnUrl = _settings.ConnectOnboardingReturnUrl,
                    Type = "account_onboarding",
                },
                cancellationToken: ct
            );

            return link.Url;
        }
        catch (StripeException ex)
        {
            LogCreateOnboardingLinkError(ex, stripeAccountId, ex.Message);
            throw new StripeConnectException(ex.Message, ex.StripeError?.Code, ex);
        }
    }

    public async Task<string> CreateDashboardLoginLinkAsync(
        string stripeAccountId,
        CancellationToken ct = default
    )
    {
        // ASVS V5.1: Validate input format
        if (
            string.IsNullOrWhiteSpace(stripeAccountId)
            || !stripeAccountId.StartsWith("acct_", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new ArgumentException(
                "Invalid Stripe account ID format.",
                nameof(stripeAccountId)
            );
        }

        try
        {
            var loginLinkService = new Stripe.AccountLoginLinkService();
            var loginLink = await loginLinkService.CreateAsync(
                stripeAccountId,
                null,
                new RequestOptions(),
                ct
            );

            return loginLink.Url;
        }
        catch (StripeException ex)
        {
            LogCreateDashboardLoginLinkError(ex, stripeAccountId, ex.Message);
            throw new StripeConnectException(ex.Message, ex.StripeError?.Code, ex);
        }
    }

    public ConnectWebhookEvent? VerifyAndParseWebhook(string json, string signature)
    {
        // OWASP A07 + PCI DSS Req 6.5.10: HMAC-SHA256 signature verification
        // Stripe CLI uses the same signing secret for both --forward-to and --forward-connect-to.
        // We try ConnectWebhookSecret first, then fall back to WebhookSecret (same value in test mode).
        // 2. Timestamp tolerance (default 300s = 5 min) — prevents replay attacks
        // 3. Multi-signature support — validates ANY valid signature in the header

        // Determine which secrets to try (Connect-specific first, then shared)
        var secretsToTry = new List<(string Name, string Secret)>();
        if (!string.IsNullOrWhiteSpace(_settings.ConnectWebhookSecret))
            secretsToTry.Add(("ConnectWebhookSecret", _settings.ConnectWebhookSecret));
        if (
            !string.IsNullOrWhiteSpace(_settings.WebhookSecret)
            && _settings.WebhookSecret != _settings.ConnectWebhookSecret
        )
            secretsToTry.Add(("WebhookSecret (fallback)", _settings.WebhookSecret));

        if (secretsToTry.Count == 0)
        {
            LogNoWebhookSecrets();
            return null;
        }

        Event stripeEvent = null!;
        foreach (var (name, secret) in secretsToTry)
        {
            try
            {
                stripeEvent = EventUtility.ConstructEvent(
                    json,
                    signature,
                    secret,
                    _settings.WebhookToleranceSeconds,
                    throwOnApiVersionMismatch: false
                );
                LogWebhookSignatureVerified(name);
                break; // success
            }
            catch (StripeException ex)
            {
                LogWebhookSignatureCheckFailed(name, ex.Message);
            }
        }

        if (stripeEvent == null)
        {
            LogInvalidWebhookSignature(secretsToTry.Count);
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

            "payout.paid" when stripeEvent.Data.Object is Payout payout => new ConnectWebhookEvent(
                stripeEvent.Id,
                stripeEvent.Type,
                stripeEvent.Account,
                null,
                new ConnectPayoutEvent(stripeEvent.Account ?? "", (decimal)payout.Amount),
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
                        (decimal)pi.AmountReceived, // gross in cents
                        (decimal)(pi.ApplicationFeeAmount ?? 0), // our fee in cents
                        pi.Currency ?? "usd",
                        pi.Metadata?.ToDictionary(k => k.Key, v => v.Value)
                            ?? new Dictionary<string, string>()
                    )
                ),

            _ => new ConnectWebhookEvent(
                stripeEvent.Id,
                stripeEvent.Type,
                stripeEvent.Account,
                null,
                null,
                null
            ),
        };
    }

    public int GetPayoutDelayDays() => _settings.PayoutDelayDays;

    public async Task<ConnectAccountUpdate> RetrieveAccountAsync(
        string stripeAccountId,
        CancellationToken ct = default
    )
    {
        // ASVS V5.1: Validate input format before external call
        if (
            string.IsNullOrWhiteSpace(stripeAccountId)
            || !stripeAccountId.StartsWith("acct_", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new ArgumentException(
                "Invalid Stripe account ID format.",
                nameof(stripeAccountId)
            );
        }

        try
        {
            var accountService = new AccountService();
            var acct = await accountService.GetAsync(stripeAccountId, cancellationToken: ct);

            return new ConnectAccountUpdate(
                acct.Id,
                acct.ChargesEnabled,
                acct.PayoutsEnabled,
                acct.DefaultCurrency,
                acct.Country,
                acct.Requirements?.DisabledReason
            );
        }
        catch (StripeException ex)
        {
            LogRetrieveAccountError(ex, stripeAccountId, ex.Message);
            throw new StripeConnectException(ex.Message, ex.StripeError?.Code, ex);
        }
    }
}
