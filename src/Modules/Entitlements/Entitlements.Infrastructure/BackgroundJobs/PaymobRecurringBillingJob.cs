// FILE-EXCEPTION: file length
using Core.Application.Helpers;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Charges Paymob card-on-file tenant subscriptions. Each billing period is reserved in
/// RecurringBillingAttempts before contacting Paymob. Unknown outcomes are reconciled by
/// order read-back and are never charged again automatically.
/// </summary>
public sealed class PaymobRecurringBillingJob(
    IServiceProvider serviceProvider,
    ILogger<PaymobRecurringBillingJob> logger
) : IAutoRegisteredJob
{
    private static readonly TimeSpan ReconciliationDelay = TimeSpan.FromMinutes(5);

    public string JobId => "entitlements-paymob-recurring-billing";
    public string CronExpression => "0 4 * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        logger.LogInformation("[{JobId}] Starting Paymob recurring billing cycle", JobId);

        var reconciled = await ReconcileUncertainAttemptsAsync(ct);
        IReadOnlyList<Guid> subscriptionIds;
        using (var discoveryScope = serviceProvider.CreateScope())
        {
            var subscriptions =
                discoveryScope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            subscriptionIds = (
                await subscriptions.GetPaymobSubscriptionsDueForRenewalAsync(
                    DateTime.UtcNow.AddHours(24),
                    ct
                )
            )
                .Select(x => x.Id)
                .ToArray();
        }

        var renewed = 0;
        var failed = 0;
        var review = 0;
        foreach (var subscriptionId in subscriptionIds)
        {
            var result = await ProcessTenantRenewalAsync(subscriptionId, ct);
            switch (result)
            {
                case RenewalResult.Succeeded:
                case RenewalResult.AlreadyCompleted:
                    renewed++;
                    break;
                case RenewalResult.RequiresReview:
                    review++;
                    break;
                default:
                    failed++;
                    break;
            }
        }

        logger.LogInformation(
            "[{JobId}] Complete. Due={Due}, Renewed={Renewed}, Failed={Failed}, RequiresReview={Review}, Reconciled={Reconciled}",
            JobId,
            subscriptionIds.Count,
            renewed,
            failed,
            review,
            reconciled
        );
    }

    private async Task<RenewalResult> ProcessTenantRenewalAsync(
        Guid subscriptionId,
        CancellationToken ct
    )
    {
        using var scope = serviceProvider.CreateScope();
        var sp = scope.ServiceProvider;
        var subscriptions = sp.GetRequiredService<ISubscriptionRepository>();
        var attempts = sp.GetRequiredService<IRecurringBillingAttemptRepository>();
        var transactions = sp.GetRequiredService<IPaymentTransactionRepository>();
        var charger = sp.GetRequiredService<IPaymobRecurringChargeClient>();
        var uow = sp.GetRequiredService<IEntitlementsUnitOfWork>();

        var subscription = await subscriptions.GetPaymobSubscriptionForRenewalAsync(
            subscriptionId,
            ct
        );
        if (
            subscription is null
            || subscription.IsDeleted
            || subscription.Status != SubscriptionStatus.Active
        )
            return RenewalResult.Skipped;

        if (
            subscription.PaymentGateway != PaymentGatewayType.Paymob
            || string.IsNullOrWhiteSpace(subscription.GatewayCustomerId)
            || !subscription.EndDate.HasValue
        )
        {
            return RenewalResult.Skipped;
        }

        if (subscription.Type is not (SubscriptionType.Monthly or SubscriptionType.Yearly))
        {
            logger.LogWarning(
                "Paymob recurring charge skipped for unsupported subscription type. SubscriptionId={SubscriptionId}, Type={Type}",
                subscription.Id,
                subscription.Type
            );
            return RenewalResult.Skipped;
        }

        if (subscription.TotalAmount <= 0)
        {
            logger.LogError(
                "Paymob recurring charge blocked because locked amount is invalid. SubscriptionId={SubscriptionId}",
                subscription.Id
            );
            return RenewalResult.RequiresReview;
        }

        var periodEnd = subscription.EndDate.Value;
        var idempotencyKey = BuildIdempotencyKey(subscription.Id, periodEnd);
        var attempt = await attempts.GetByIdempotencyKeyAsync(idempotencyKey, ct);
        if (attempt is not null)
        {
            if (attempt.Status == RecurringBillingAttemptStatus.Succeeded)
                return RenewalResult.AlreadyCompleted;
            if (attempt.Status == RecurringBillingAttemptStatus.Failed)
                return RenewalResult.Failed;
            if (
                attempt.Status
                is RecurringBillingAttemptStatus.Charging
                    or RecurringBillingAttemptStatus.RequiresReview
            )
                return await ReconcileAttemptAsync(
                    attempt,
                    subscription,
                    charger,
                    transactions,
                    uow,
                    ct
                );
        }
        else
        {
            attempt = new RecurringBillingAttempt
            {
                Id = Guid.NewGuid(),
                TenantId = subscription.TenantId,
                SubscriptionId = subscription.Id,
                SubjectType = RecurringBillingSubjectType.TenantSubscription,
                Gateway = PaymentGatewayType.Paymob,
                IdempotencyKey = idempotencyKey,
                BillingPeriodEndUtc = periodEnd,
                Amount = subscription.TotalAmount,
                Currency = subscription.Currency,
                Status = RecurringBillingAttemptStatus.Reserved,
                AttemptCount = 0,
                CreatedAt = DateTime.UtcNow,
            };

            await attempts.AddAsync(attempt, ct);
            try
            {
                await uow.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                logger.LogWarning(
                    ex,
                    "Concurrent Paymob renewal reservation rejected. SubscriptionId={SubscriptionId}, IdempotencyKey={IdempotencyKey}",
                    subscription.Id,
                    idempotencyKey
                );
                return RenewalResult.Skipped;
            }
        }

        var currency = attempt.Currency.ToString().ToUpperInvariant();
        var amountInSmallestUnit = CurrencyHelper.ToSmallestUnit(attempt.Amount, currency);

        try
        {
            if (attempt.Status == RecurringBillingAttemptStatus.Reserved)
            {
                var orderId = await charger.CreateOrderAsync(
                    amountInSmallestUnit,
                    currency,
                    $"scripe-recurring-{attempt.Id:N}",
                    ct
                );
                attempt.GatewayOrderId = orderId.ToString();
                attempt.Status = RecurringBillingAttemptStatus.OrderCreated;
                attempt.ConcurrencyStamp = Guid.NewGuid();
                await uow.SaveChangesAsync(ct);
            }

            if (!long.TryParse(attempt.GatewayOrderId, out var persistedOrderId))
                return await MarkRequiresReviewAsync(
                    attempt,
                    "Paymob order id is missing or invalid.",
                    uow,
                    ct
                );

            var paymentToken = await charger.CreatePaymentKeyAsync(
                persistedOrderId,
                amountInSmallestUnit,
                currency,
                ct
            );

            attempt.Status = RecurringBillingAttemptStatus.Charging;
            attempt.AttemptCount++;
            attempt.ChargeStartedAt = DateTime.UtcNow;
            attempt.FailureReason = null;
            attempt.ConcurrencyStamp = Guid.NewGuid();
            await uow.SaveChangesAsync(ct);

            var charge = await charger.ChargeTokenAsync(
                subscription.GatewayCustomerId,
                paymentToken,
                ct
            );

            return charge.Outcome switch
            {
                PaymobChargeOutcome.Succeeded
                    when !string.IsNullOrWhiteSpace(charge.TransactionId) =>
                    await FinalizeSuccessAsync(
                        attempt,
                        subscription,
                        charge.TransactionId,
                        transactions,
                        uow,
                        ct
                    ),
                PaymobChargeOutcome.Declined => await FinalizeFailureAsync(
                    attempt,
                    subscription,
                    charge.TransactionId,
                    charge.FailureReason ?? "Payment declined by Paymob.",
                    transactions,
                    uow,
                    ct
                ),
                _ => await MarkRequiresReviewAsync(
                    attempt,
                    charge.FailureReason ?? "Paymob charge outcome is unknown.",
                    uow,
                    ct
                ),
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Paymob renewal failed before a confirmed charge outcome. SubscriptionId={SubscriptionId}, AttemptId={AttemptId}",
                subscription.Id,
                attempt.Id
            );

            if (attempt.Status == RecurringBillingAttemptStatus.Charging)
            {
                return await MarkRequiresReviewAsync(
                    attempt,
                    "Paymob charge outcome is unknown after an internal failure.",
                    uow,
                    ct
                );
            }

            attempt.FailureReason = Sanitize(ex.Message);
            attempt.ConcurrencyStamp = Guid.NewGuid();
            await uow.SaveChangesAsync(ct);
            return RenewalResult.Failed;
        }
    }

    private async Task<int> ReconcileUncertainAttemptsAsync(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var sp = scope.ServiceProvider;
        var attempts = sp.GetRequiredService<IRecurringBillingAttemptRepository>();
        var subscriptions = sp.GetRequiredService<ISubscriptionRepository>();
        var transactions = sp.GetRequiredService<IPaymentTransactionRepository>();
        var charger = sp.GetRequiredService<IPaymobRecurringChargeClient>();
        var uow = sp.GetRequiredService<IEntitlementsUnitOfWork>();

        var unresolved = await attempts.GetUnresolvedAsync(
            PaymentGatewayType.Paymob,
            DateTime.UtcNow.Subtract(ReconciliationDelay),
            200,
            ct
        );

        var resolved = 0;
        foreach (var attempt in unresolved)
        {
            if (attempt.SubjectType != RecurringBillingSubjectType.TenantSubscription)
                continue;

            var subscription = await subscriptions.GetPaymobSubscriptionForRenewalAsync(
                attempt.SubscriptionId,
                ct
            );
            if (subscription is null)
            {
                await MarkRequiresReviewAsync(attempt, "Subscription no longer exists.", uow, ct);
                continue;
            }

            try
            {
                var result = await ReconcileAttemptAsync(
                    attempt,
                    subscription,
                    charger,
                    transactions,
                    uow,
                    ct
                );
                if (result is RenewalResult.Succeeded or RenewalResult.Failed)
                    resolved++;
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation(
                    "Concurrent Paymob reconciliation already changed attempt {AttemptId}",
                    attempt.Id
                );
            }
            catch (DbUpdateException ex)
            {
                logger.LogWarning(
                    ex,
                    "Concurrent Paymob reconciliation hit a durable uniqueness guard. AttemptId={AttemptId}",
                    attempt.Id
                );
            }
        }

        return resolved;
    }

    private async Task<RenewalResult> ReconcileAttemptAsync(
        RecurringBillingAttempt attempt,
        TenantSubscription subscription,
        IPaymobRecurringChargeClient charger,
        IPaymentTransactionRepository transactions,
        IEntitlementsUnitOfWork uow,
        CancellationToken ct
    )
    {
        if (!long.TryParse(attempt.GatewayOrderId, out var orderId))
            return await MarkRequiresReviewAsync(
                attempt,
                "Cannot reconcile without a Paymob order id.",
                uow,
                ct
            );

        var currency = attempt.Currency.ToString().ToUpperInvariant();
        var status = await charger.GetOrderStatusAsync(
            orderId,
            CurrencyHelper.ToSmallestUnit(attempt.Amount, currency),
            currency,
            ct
        );
        attempt.LastReconciledAt = DateTime.UtcNow;

        return status.State switch
        {
            PaymobOrderState.Succeeded when !string.IsNullOrWhiteSpace(status.TransactionId) =>
                await FinalizeSuccessAsync(
                    attempt,
                    subscription,
                    status.TransactionId,
                    transactions,
                    uow,
                    ct
                ),
            PaymobOrderState.Failed => await FinalizeFailureAsync(
                attempt,
                subscription,
                status.TransactionId,
                status.FailureReason ?? "Payment declined by Paymob.",
                transactions,
                uow,
                ct
            ),
            PaymobOrderState.Mismatch => await MarkRequiresReviewAsync(
                attempt,
                "Paymob order amount or currency mismatch.",
                uow,
                ct
            ),
            _ => await MarkRequiresReviewAsync(
                attempt,
                status.FailureReason ?? "Paymob order is not in a terminal state.",
                uow,
                ct
            ),
        };
    }

    private static async Task<RenewalResult> FinalizeSuccessAsync(
        RecurringBillingAttempt attempt,
        TenantSubscription subscription,
        string transactionId,
        IPaymentTransactionRepository transactions,
        IEntitlementsUnitOfWork uow,
        CancellationToken ct
    )
    {
        if (attempt.Status == RecurringBillingAttemptStatus.Succeeded)
            return RenewalResult.AlreadyCompleted;

        var existingTransaction = await transactions.GetByGatewayTransactionIdAsync(
            transactionId,
            ct
        );
        if (existingTransaction is null)
        {
            await transactions.AddAsync(
                new PaymentTransaction
                {
                    TenantId = subscription.TenantId,
                    Gateway = PaymentGatewayType.Paymob,
                    GatewayTransactionId = transactionId,
                    Amount = attempt.Amount,
                    Currency = attempt.Currency,
                    Status = TransactionStatus.Succeeded,
                    ProcessedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        if (subscription.EndDate == attempt.BillingPeriodEndUtc)
        {
            subscription.EndDate =
                subscription.Type == SubscriptionType.Yearly
                    ? attempt.BillingPeriodEndUtc.AddYears(1)
                    : attempt.BillingPeriodEndUtc.AddMonths(1);
        }

        subscription.Status = SubscriptionStatus.Active;
        subscription.IsActive = true;
        subscription.GracePeriodEndsAt = null;
        subscription.ConcurrencyStamp = Guid.NewGuid();

        attempt.Status = RecurringBillingAttemptStatus.Succeeded;
        attempt.GatewayTransactionId = transactionId;
        attempt.FailureReason = null;
        attempt.CompletedAt = DateTime.UtcNow;
        attempt.ConcurrencyStamp = Guid.NewGuid();
        await uow.SaveChangesAsync(ct);
        return RenewalResult.Succeeded;
    }

    private static async Task<RenewalResult> FinalizeFailureAsync(
        RecurringBillingAttempt attempt,
        TenantSubscription subscription,
        string? transactionId,
        string reason,
        IPaymentTransactionRepository transactions,
        IEntitlementsUnitOfWork uow,
        CancellationToken ct
    )
    {
        var safeReason = Sanitize(reason);
        var auditTransactionId = string.IsNullOrWhiteSpace(transactionId)
            ? $"paymob-declined-{attempt.Id:N}"
            : transactionId;
        if (await transactions.GetByGatewayTransactionIdAsync(auditTransactionId, ct) is null)
        {
            await transactions.AddAsync(
                new PaymentTransaction
                {
                    TenantId = subscription.TenantId,
                    Gateway = PaymentGatewayType.Paymob,
                    GatewayTransactionId = auditTransactionId,
                    Amount = attempt.Amount,
                    Currency = attempt.Currency,
                    Status = TransactionStatus.Failed,
                    FailureReason = safeReason,
                    ProcessedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        subscription.Status = SubscriptionStatus.PastDue;
        subscription.GracePeriodEndsAt = DateTime.UtcNow.AddDays(
            subscription.Edition?.GracePeriodDays ?? 7
        );
        subscription.ConcurrencyStamp = Guid.NewGuid();

        attempt.Status = RecurringBillingAttemptStatus.Failed;
        attempt.GatewayTransactionId = transactionId;
        attempt.FailureReason = safeReason;
        attempt.CompletedAt = DateTime.UtcNow;
        attempt.ConcurrencyStamp = Guid.NewGuid();
        await uow.SaveChangesAsync(ct);
        return RenewalResult.Failed;
    }

    private static async Task<RenewalResult> MarkRequiresReviewAsync(
        RecurringBillingAttempt attempt,
        string reason,
        IEntitlementsUnitOfWork uow,
        CancellationToken ct
    )
    {
        attempt.Status = RecurringBillingAttemptStatus.RequiresReview;
        attempt.FailureReason = Sanitize(reason);
        attempt.LastReconciledAt = DateTime.UtcNow;
        attempt.ConcurrencyStamp = Guid.NewGuid();
        await uow.SaveChangesAsync(ct);
        return RenewalResult.RequiresReview;
    }

    private static string BuildIdempotencyKey(Guid subscriptionId, DateTime periodEndUtc) =>
        $"paymob:tenant-renewal:{subscriptionId:N}:{periodEndUtc.ToUniversalTime().Ticks}";

    private static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Payment processing failed.";
        var sanitized = value.Replace("\r", " ").Replace("\n", " ").Trim();
        return sanitized.Length <= 1000 ? sanitized : sanitized[..1000];
    }

    private enum RenewalResult
    {
        Skipped,
        Succeeded,
        AlreadyCompleted,
        Failed,
        RequiresReview,
    }
}
