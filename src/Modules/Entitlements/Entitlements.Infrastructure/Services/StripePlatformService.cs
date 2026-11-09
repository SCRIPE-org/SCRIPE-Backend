using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using AppAbstractions = Entitlements.Application.Abstractions;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Infrastructure implementation of IStripePlatformService.
/// Calls the Stripe API using the platform's own API key (not Connect) to
/// retrieve account details, balance, transactions, and payouts.
///
/// SECURITY: Only callable by system admins (enforced at controller level).
/// </summary>
public sealed class StripePlatformService : AppAbstractions.IStripePlatformService
{
    private readonly StripeSettings _settings;
    private readonly ILogger<StripePlatformService> _logger;

    public StripePlatformService(
        IOptions<StripeSettings> settings,
        ILogger<StripePlatformService> logger
    )
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<AppAbstractions.PlatformAccountInfo> GetAccountInfoAsync(
        CancellationToken ct = default
    )
    {
        var service = new AccountService();
        var account = await service.GetSelfAsync(cancellationToken: ct);

        return new AppAbstractions.PlatformAccountInfo(
            AccountId: account.Id,
            BusinessName: account.BusinessProfile?.Name ?? account.Settings?.Dashboard?.DisplayName,
            Email: account.Email,
            Country: account.Country,
            DefaultCurrency: account.DefaultCurrency,
            ChargesEnabled: account.ChargesEnabled,
            PayoutsEnabled: account.PayoutsEnabled,
            DetailsSubmitted: account.DetailsSubmitted,
            BusinessType: account.BusinessType,
            SupportPhone: account.BusinessProfile?.SupportPhone,
            SupportEmail: account.BusinessProfile?.SupportEmail,
            SupportUrl: account.BusinessProfile?.SupportUrl,
            StatementDescriptor: account.Settings?.Payments?.StatementDescriptor
        );
    }

    public async Task<AppAbstractions.PlatformBalanceInfo> GetBalanceAsync(
        CancellationToken ct = default
    )
    {
        var service = new BalanceService();
        var balance = await service.GetAsync(cancellationToken: ct);

        return new AppAbstractions.PlatformBalanceInfo(
            Available: balance
                .Available?.Select(b => new AppAbstractions.BalanceAmount(b.Currency, b.Amount))
                .ToList()
                ?? new List<AppAbstractions.BalanceAmount>(),
            Pending: balance
                .Pending?.Select(b => new AppAbstractions.BalanceAmount(b.Currency, b.Amount))
                .ToList()
                ?? new List<AppAbstractions.BalanceAmount>(),
            ConnectReserved: balance
                .ConnectReserved?.Select(b => new AppAbstractions.BalanceAmount(
                    b.Currency,
                    b.Amount
                ))
                .ToList()
                ?? new List<AppAbstractions.BalanceAmount>()
        );
    }

    public async Task<List<AppAbstractions.PlatformBalanceTransaction>> GetRecentTransactionsAsync(
        int limit = 10,
        CancellationToken ct = default
    )
    {
        var service = new BalanceTransactionService();
        var transactions = await service.ListAsync(
            new BalanceTransactionListOptions { Limit = limit },
            cancellationToken: ct
        );

        return transactions
            .Data.Select(t => new AppAbstractions.PlatformBalanceTransaction(
                Id: t.Id,
                Type: t.Type,
                Amount: t.Amount,
                Fee: t.Fee,
                Net: t.Net,
                Currency: t.Currency,
                Description: t.Description,
                Source: t.SourceId,
                Created: t.Created,
                Status: t.Status
            ))
            .ToList();
    }

    public async Task<List<AppAbstractions.PlatformPayout>> GetRecentPayoutsAsync(
        int limit = 5,
        CancellationToken ct = default
    )
    {
        var service = new PayoutService();
        var payouts = await service.ListAsync(
            new PayoutListOptions { Limit = limit },
            cancellationToken: ct
        );

        return payouts
            .Data.Select(p => new AppAbstractions.PlatformPayout(
                Id: p.Id,
                Amount: p.Amount,
                Currency: p.Currency,
                Status: p.Status,
                ArrivalDate: p.ArrivalDate,
                Method: p.Method,
                Description: p.Description,
                Type: p.Type,
                Created: p.Created
            ))
            .ToList();
    }

    public AppAbstractions.PlatformStripeLinks GetDashboardLinks()
    {
        var isLive =
            !string.IsNullOrEmpty(_settings.SecretKey)
            && _settings.SecretKey.StartsWith("sk_live_", StringComparison.OrdinalIgnoreCase);
        var prefix = isLive ? "" : "/test";

        return new AppAbstractions.PlatformStripeLinks(
            Dashboard: $"https://dashboard.stripe.com{prefix}",
            Payments: $"https://dashboard.stripe.com{prefix}/payments",
            Payouts: $"https://dashboard.stripe.com{prefix}/payouts",
            Connect: $"https://dashboard.stripe.com{prefix}/connect/accounts/overview",
            Developers: $"https://dashboard.stripe.com{prefix}/developers",
            Webhooks: $"https://dashboard.stripe.com{prefix}/webhooks",
            Events: $"https://dashboard.stripe.com{prefix}/events",
            Customers: $"https://dashboard.stripe.com{prefix}/customers"
        );
    }
}
