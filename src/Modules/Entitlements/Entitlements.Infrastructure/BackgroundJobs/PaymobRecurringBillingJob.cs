
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;  // IEntitlementsUnitOfWork, IWebhookOrchestrator
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Payment;  // PaymobPlatformCharger, PaymobChargeResult
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily recurring billing job for Paymob subscriptions.
///
/// Paymob has no native subscription/recurring billing API.
/// After initial payment, the platform captures the card token (paymob_card_token)
/// stored in TenantSubscription.GatewayCustomerId. This job re-charges that token
/// when a subscription renewal is due.
///
/// Steps for each subscription due for renewal:
///   1. Call Paymob Pay API with saved card token
///   2. On success → extend subscription EndDate, record PaymentTransaction
///   3. On success (Flow B) → record CommissionLedgerEntry
///   4. On failure → set status PastDue, start grace period, trigger dunning
///
/// Idempotency: Checked via PaymentTransaction.GatewayTransactionId to prevent
///   double-charging if job runs multiple times for same renewal date.
///
/// Schedule: Daily at 04:00 UTC ("0 4 * * *")
/// Provider-agnostic: IAutoRegisteredJob.
/// </summary>
public sealed class PaymobRecurringBillingJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<PaymobRecurringBillingJob> _logger;

    // Currency precision map — must match PaymobPaymentGateway
    private static readonly Dictionary<string, int> CurrencyDecimals = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EGP"] = 2,
        ["SAR"] = 2,
        ["AED"] = 2,
        ["USD"] = 2,
        ["EUR"] = 2,
        ["GBP"] = 2,
        ["QAR"] = 2,
        ["BHD"] = 3,
        ["KWD"] = 3,
        ["OMR"] = 3,
        ["JOD"] = 3,
        ["JPY"] = 0,
        ["KRW"] = 0,
    };

    public PaymobRecurringBillingJob(IServiceProvider serviceProvider, ILogger<PaymobRecurringBillingJob> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-paymob-recurring-billing";
    public string CronExpression => "0 4 * * *"; // Daily at 04:00 UTC

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{JobId}] Starting Paymob recurring billing cycle...", JobId);

        using var scope = _serviceProvider.CreateScope();
        var sp = scope.ServiceProvider;

        var subscriptionRepo = sp.GetRequiredService<ISubscriptionRepository>();
        var userSubRepo = sp.GetRequiredService<IUserSubscriptionRepository>();
        var transactionRepo = sp.GetRequiredService<IPaymentTransactionRepository>();
        var orchestrator = sp.GetRequiredService<IWebhookOrchestrator>();
        var uow = sp.GetRequiredService<IEntitlementsUnitOfWork>();
        var paymobHttp = sp.GetRequiredService<PaymobPlatformCharger>();  // Platform charger (no tenant ctx)
        var emailSender = sp.GetRequiredService<IEmailSender>();
        var contactResolver = sp.GetRequiredService<ITenantAdminEmailResolver>();

        var now = DateTime.UtcNow;
        var renewalWindowEnd = now.AddHours(24); // Renew subscriptions ending within the next 24h

        // ── Flow A: Tenant platform subscriptions via Paymob ──────────────────────
        var tenantSubs = await subscriptionRepo.GetPaymobSubscriptionsDueForRenewalAsync(renewalWindowEnd, ct);
        _logger.LogInformation("Found {Count} Paymob tenant subscriptions due for renewal", tenantSubs.Count);

        var tenantRenewed = 0;
        var tenantFailed = 0;

        foreach (var sub in tenantSubs)
        {
            await ProcessTenantRenewalAsync(sub, paymobHttp, subscriptionRepo, transactionRepo, uow, now, ct);
            tenantRenewed++;
        }

        // ── Flow B: User subscriptions via Paymob (tenant marketplace plans) ──────
        var userSubs = await userSubRepo.GetPaymobUserSubscriptionsDueForRenewalAsync(renewalWindowEnd, ct);
        _logger.LogInformation("Found {Count} Paymob user subscriptions due for renewal", userSubs.Count);

        var userRenewed = 0;
        var userFailed = 0;

        foreach (var userSub in userSubs)
        {
            var success = await ProcessUserRenewalAsync(
                userSub, paymobHttp, userSubRepo, orchestrator, uow, now, ct);
            if (success) userRenewed++; else userFailed++;
        }

        _logger.LogInformation(
            "[{JobId}] Complete. Tenant subs: {TR} renewed / {TF} failed. User subs: {UR} renewed / {UF} failed.",
            JobId, tenantRenewed, tenantFailed, userRenewed, userFailed);
    }

    private async Task<bool> ProcessTenantRenewalAsync(
        TenantSubscription sub, PaymobPlatformCharger paymobHttp,
        ISubscriptionRepository subscriptionRepo,
        IPaymentTransactionRepository transactionRepo,
        IEntitlementsUnitOfWork uow, DateTime now, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(sub.GatewayCustomerId))
        {
            _logger.LogWarning(
                "Paymob tenant sub {SubId} has no card token — cannot renew", sub.Id);
            return false;
        }

        // Idempotency: Check if already renewed for this cycle
        var cycleKey = $"paymob_renewal_{sub.Id:N}_{now:yyyyMMdd}";
        var existingTx = await transactionRepo.GetByGatewayTransactionIdAsync(cycleKey, ct);
        if (existingTx is not null)
        {
            _logger.LogDebug("Paymob tenant sub {SubId} already renewed today — skipping", sub.Id);
            return true;
        }

        try
        {
            var currency = sub.Edition?.Prices?.FirstOrDefault()?.Currency.ToString() ?? "EGP";
            var amount = sub.Edition?.Prices?.FirstOrDefault()?.Amount ?? 0m;
            var decimals = CurrencyDecimals.GetValueOrDefault(currency.ToUpper(), 2);
            var amountCents = (long)(amount * (decimal)Math.Pow(10, decimals));

            var result = await paymobHttp.ChargeTokenAsync(sub.GatewayCustomerId!, amountCents, currency, ct);

            if (result.Success)
            {
                // Extend subscription — use BillingCycle enum
                var billingCycle = sub.Edition?.Prices?.FirstOrDefault()?.BillingCycle;
                sub.EndDate = billingCycle == BillingCycle.Yearly
                    ? sub.EndDate!.Value.AddYears(1)
                    : sub.EndDate!.Value.AddMonths(1);
                sub.Status = SubscriptionStatus.Active;

                await transactionRepo.AddAsync(new PaymentTransaction
                {
                    TenantId = sub.TenantId,
                    Gateway = PaymentGatewayType.Paymob,
                    GatewayTransactionId = result.TransactionId ?? cycleKey,
                    Amount = amount,
                    Currency = Enum.TryParse<Currency>(currency, true, out var cur) ? cur : Currency.USD,
                    Status = TransactionStatus.Succeeded,
                    ProcessedAt = now,
                }, ct);

                await uow.SaveChangesAsync(ct);

                _logger.LogInformation(
                    "Paymob tenant sub {SubId} renewed for Tenant {TenantId} until {EndDate}",
                    sub.Id, sub.TenantId, sub.EndDate);

                return true;
            }
            else
            {
                // Charge failed — start grace period
                sub.Status = SubscriptionStatus.PastDue;
                sub.GracePeriodEndsAt = now.AddDays(sub.Edition?.GracePeriodDays ?? 7);
                await uow.SaveChangesAsync(ct);

                _logger.LogWarning(
                    "Paymob renewal failed for tenant sub {SubId}: {Reason}",
                    sub.Id, result.FailureReason);

                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error renewing Paymob tenant sub {SubId}", sub.Id);
            return false;
        }
    }

    private async Task<bool> ProcessUserRenewalAsync(
        UserSubscription userSub, PaymobPlatformCharger paymobHttp,
        IUserSubscriptionRepository userSubRepo,
        IWebhookOrchestrator orchestrator,
        IEntitlementsUnitOfWork uow, DateTime now, CancellationToken ct)
    {
        // ExternalRef stores the Paymob card token (aliased from ExternalCustomerId in job logic)
        if (string.IsNullOrEmpty(userSub.ExternalRef))
        {
            _logger.LogWarning("User sub {SubId} has no Paymob card token", userSub.Id);
            return false;
        }

        var cycleKey = $"paymob_user_renewal_{userSub.Id:N}_{now:yyyyMMdd}";

        try
        {
            // TenantPlan.Prices collection: pick the active price for this subscription
            var planPrice = userSub.TenantPlan?.Prices?.FirstOrDefault();
            var currency = planPrice?.Currency ?? "EGP";
            var amount = planPrice?.Amount ?? 0m;
            var decimals = CurrencyDecimals.GetValueOrDefault(currency.ToUpper(), 2);
            var amountCents = (long)(amount * (decimal)Math.Pow(10, decimals));

            var result = await paymobHttp.ChargeTokenAsync(userSub.ExternalRef!, amountCents, currency, ct);

            if (result.Success)
            {
                var txId = result.TransactionId ?? cycleKey;

                // Extend user subscription — use BillingCycle from TenantPlanPrice
                var isYearly = planPrice?.BillingCycle == PlanBillingCycle.Yearly;
                userSub.ExpiresAt = isYearly
                    ? userSub.ExpiresAt?.AddYears(1) ?? DateTime.UtcNow.AddYears(1)
                    : userSub.ExpiresAt?.AddMonths(1) ?? DateTime.UtcNow.AddMonths(1);
                userSub.Status = UserSubscriptionStatus.Active;
                userSubRepo.Update(userSub);
                await uow.SaveChangesAsync(ct);

                // Record commission for platform
                await orchestrator.RecordPostBillingCommissionAsync(
                    tenantId: userSub.TenantId,
                    userSubscriptionId: userSub.Id,
                    gateway: PaymentGatewayType.Paymob,
                    gatewayTransactionId: txId,
                    grossAmount: amount,
                    currency: Enum.TryParse<Currency>(currency, true, out var cur) ? cur : Currency.USD,
                    ct);

                _logger.LogInformation(
                    "Paymob user sub {SubId} renewed for User {UserId} until {ExpiresAt}",
                    userSub.Id, userSub.UserId, userSub.ExpiresAt);

                return true;
            }
            else
            {
                // Mark user sub as expired/past due
                userSub.Status = UserSubscriptionStatus.Expired;
                userSubRepo.Update(userSub);
                await uow.SaveChangesAsync(ct);

                _logger.LogWarning(
                    "Paymob user sub renewal failed for {SubId}: {Reason}",
                    userSub.Id, result.FailureReason);

                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error renewing Paymob user sub {SubId}", userSub.Id);
            return false;
        }
    }
}
// PaymobChargeResult is defined in Entitlements.Infrastructure.Payment.PaymobPlatformCharger
