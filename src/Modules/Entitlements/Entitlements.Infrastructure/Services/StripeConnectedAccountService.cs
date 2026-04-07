using Core.Application.Abstractions.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Stripe Connect implementation for tenant-managed end-user payments.
/// Uses Standard Connect accounts (tenants get full Stripe Dashboard access).
///
/// Flow:
/// 1. Tenant enables online payments → CreateConnectedAccountAsync
/// 2. Tenant completes Stripe KYC → CreateOnboardingLinkAsync  
/// 3. End-user subscribes → CreateConnectedCheckoutAsync (with application_fee_amount)
/// 4. Platform gets commission → Stripe automatically splits the payment
/// </summary>
public class StripeConnectedAccountService : IConnectedAccountService
{
    private readonly StripeSettings _settings;
    private readonly ILogger<StripeConnectedAccountService> _logger;

    public StripeConnectedAccountService(
        IOptions<StripeSettings> settings,
        ILogger<StripeConnectedAccountService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
        StripeConfiguration.ApiKey = _settings.SecretKey;
    }

    // ── Onboarding ──

    public async Task<ConnectedAccountResult> CreateConnectedAccountAsync(
        Guid tenantId,
        string email,
        string businessName,
        string country,
        CancellationToken ct = default)
    {
        try
        {
            var service = new AccountService();
            var account = await service.CreateAsync(new AccountCreateOptions
            {
                Type = "standard", // Standard type — tenant has full Stripe Dashboard
                Email = email,
                BusinessProfile = new AccountBusinessProfileOptions
                {
                    Name = businessName,
                },
                Country = country,
                Metadata = new Dictionary<string, string>
                {
                    ["tenant_id"] = tenantId.ToString(),
                    ["source"] = "nexora_platform",
                },
            }, new RequestOptions
            {
                IdempotencyKey = $"connect-account-{tenantId}",
            }, ct);

            _logger.LogInformation(
                "Created Stripe Connected Account {AccountId} for tenant {TenantId}",
                account.Id, tenantId);

            return new ConnectedAccountResult(account.Id);
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex,
                "Failed to create connected account for tenant {TenantId}: {Error}",
                tenantId, ex.Message);
            throw;
        }
    }

    public async Task<AccountOnboardingResult> CreateOnboardingLinkAsync(
        string accountId,
        string returnUrl,
        string refreshUrl,
        CancellationToken ct = default)
    {
        var service = new AccountLinkService();
        var link = await service.CreateAsync(new AccountLinkCreateOptions
        {
            Account = accountId,
            Type = "account_onboarding",
            ReturnUrl = returnUrl,
            RefreshUrl = refreshUrl,
        }, cancellationToken: ct);

        _logger.LogInformation(
            "Created onboarding link for account {AccountId}, expires {ExpiresAt}",
            accountId, link.ExpiresAt);

        return new AccountOnboardingResult(link.Url, link.ExpiresAt);
    }

    public async Task<AccountStatusResult> GetAccountStatusAsync(
        string accountId,
        CancellationToken ct = default)
    {
        var service = new AccountService();
        var account = await service.GetAsync(accountId, cancellationToken: ct);

        return new AccountStatusResult(
            account.Id,
            account.ChargesEnabled,
            account.PayoutsEnabled,
            account.DetailsSubmitted,
            account.BusinessType,
            account.Country);
    }

    // ── Checkout (Tenant → End-User) ──

    public async Task<CheckoutSessionResult> CreateConnectedCheckoutAsync(
        CreateConnectedCheckoutRequest request,
        CancellationToken ct = default)
    {
        try
        {
            // Calculate platform fee in cents
            var feeAmountCents = CalculatePlatformFee(request);

            var options = new Stripe.Checkout.SessionCreateOptions
            {
                Customer = request.CustomerId,
                Mode = "subscription",
                SuccessUrl = request.SuccessUrl,
                CancelUrl = request.CancelUrl,
                LineItems = new List<Stripe.Checkout.SessionLineItemOptions>
                {
                    new()
                    {
                        Price = request.PriceId,
                        Quantity = 1,
                    },
                },
                SubscriptionData = new Stripe.Checkout.SessionSubscriptionDataOptions
                {
                    ApplicationFeePercent = request.PlatformFeePercent,
                },
                Metadata = new Dictionary<string, string>
                {
                    ["tenant_id"] = request.TenantId.ToString(),
                    ["user_id"] = request.UserId.ToString(),
                    ["tenant_plan_id"] = request.TenantPlanId.ToString(),
                    ["source"] = "nexora_user_checkout",
                },
            };

            if (request.TrialDays.HasValue && request.TrialDays > 0)
            {
                options.SubscriptionData.TrialPeriodDays = request.TrialDays.Value;
            }

            var service = new Stripe.Checkout.SessionService();
            var session = await service.CreateAsync(options, new RequestOptions
            {
                StripeAccount = request.ConnectedAccountId,
                IdempotencyKey = $"user-checkout-{request.UserId}-{request.TenantPlanId}-{DateTime.UtcNow:yyyyMMddHH}",
            }, ct);

            _logger.LogInformation(
                "Created connected checkout {SessionId} for user {UserId} on account {AccountId}",
                session.Id, request.UserId, request.ConnectedAccountId);

            return new CheckoutSessionResult(session.Id, session.Url);
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex,
                "Failed to create connected checkout for user {UserId}: {Error}",
                request.UserId, ex.Message);
            throw;
        }
    }

    public async Task<BillingPortalResult> CreateConnectedBillingPortalAsync(
        string customerId,
        string connectedAccountId,
        string returnUrl,
        CancellationToken ct = default)
    {
        var service = new Stripe.BillingPortal.SessionService();
        var session = await service.CreateAsync(
            new Stripe.BillingPortal.SessionCreateOptions
            {
                Customer = customerId,
                ReturnUrl = returnUrl,
            },
            new RequestOptions { StripeAccount = connectedAccountId },
            ct);

        return new BillingPortalResult(session.Url);
    }

    // ── Customer on Connected Account ──

    public async Task<string> CreateConnectedCustomerAsync(
        string connectedAccountId,
        string email,
        string name,
        Dictionary<string, string>? metadata = null,
        CancellationToken ct = default)
    {
        var service = new CustomerService();
        var customer = await service.CreateAsync(new CustomerCreateOptions
        {
            Email = email,
            Name = name,
            Metadata = metadata ?? new Dictionary<string, string>(),
        }, new RequestOptions
        {
            StripeAccount = connectedAccountId,
        }, ct);

        _logger.LogInformation(
            "Created connected customer {CustomerId} on account {AccountId}",
            customer.Id, connectedAccountId);

        return customer.Id;
    }

    // ── Payouts & Revenue ──

    public async Task<BalanceResult> GetAccountBalanceAsync(
        string accountId,
        CancellationToken ct = default)
    {
        var service = new BalanceService();
        var balance = await service.GetAsync(
            new RequestOptions { StripeAccount = accountId },
            ct);

        var available = balance.Available?.FirstOrDefault();
        var pending = balance.Pending?.FirstOrDefault();

        return new BalanceResult(
            (available?.Amount ?? 0) / 100m,
            (pending?.Amount ?? 0) / 100m,
            available?.Currency ?? _settings.DefaultCurrency);
    }

    public async Task<IReadOnlyList<PayoutResult>> ListPayoutsAsync(
        string accountId,
        int limit = 10,
        CancellationToken ct = default)
    {
        var service = new PayoutService();
        var payouts = await service.ListAsync(
            new PayoutListOptions { Limit = limit },
            new RequestOptions { StripeAccount = accountId },
            ct);

        return payouts.Data.Select(p => new PayoutResult(
            p.Id,
            p.Amount / 100m,
            p.Currency,
            p.Status,
            p.ArrivalDate)).ToList();
    }

    // ── Helpers ──

    private static long CalculatePlatformFee(CreateConnectedCheckoutRequest request)
    {
        // Fee = (amount * percent/100) + fixed
        var percentFee = request.PlatformFeePercent / 100m;
        var fixedFee = request.PlatformFeeFixedCents ?? 0;
        // Note: actual fee calculation happens via ApplicationFeePercent in Stripe
        return (long)fixedFee;
    }
}
