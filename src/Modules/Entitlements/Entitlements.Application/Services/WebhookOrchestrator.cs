// FILE-EXCEPTION: file length

using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Events;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Services;

/// <summary>
/// Centralised webhook processing orchestrator.
/// All payment gateways delegate here after signature verification to ensure
/// identical subscription lifecycle, invoice creation, transaction recording,
/// commission tracking, and event dispatch regardless of gateway.
/// </summary>
public sealed class WebhookOrchestrator : IWebhookOrchestrator
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly ICustomerAccountSubscriptionRepository _userSubRepo;
    private readonly ICommissionLedgerRepository _ledgerRepo;
    private readonly ITenantStripeAccountRepository _stripeAccountRepo;
    private readonly IConnectPlatformSettingsRepository _settingsRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILogger<WebhookOrchestrator> _logger;

    public WebhookOrchestrator(
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IPaymentTransactionRepository transactionRepo,
        ICustomerAccountSubscriptionRepository userSubRepo,
        ICommissionLedgerRepository ledgerRepo,
        ITenantStripeAccountRepository stripeAccountRepo,
        IConnectPlatformSettingsRepository settingsRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILogger<WebhookOrchestrator> logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _transactionRepo = transactionRepo;
        _userSubRepo = userSubRepo;
        _ledgerRepo = ledgerRepo;
        _stripeAccountRepo = stripeAccountRepo;
        _settingsRepo = settingsRepo;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _logger = logger;
    }

    // ── Idempotency ────────────────────────────────────────────────────────────────

    public async Task<bool> IsTransactionAlreadyProcessedAsync(
        string gatewayTransactionId,
        CancellationToken ct
    )
    {
        var existing = await _transactionRepo.GetByGatewayTransactionIdAsync(
            gatewayTransactionId,
            ct
        );
        if (existing is not null)
        {
            _logger.LogInformation(
                "Duplicate webhook skipped — transaction {TxId} already processed",
                gatewayTransactionId
            );
            return true;
        }
        return false;
    }

    // ── Flow A: Tenant ↔ Platform ──────────────────────────────────────────────────

    public async Task<Result> ActivateTenantSubscriptionAsync(
        Guid subscriptionId,
        PaymentGatewayType gateway,
        string gatewayCustomerId,
        string gatewaySubscriptionId,
        decimal amount,
        Currency currency,
        string gatewayTransactionId,
        CancellationToken ct
    )
    {
        if (
            await _transactionRepo.GetByGatewayTransactionIdAsync(gatewayTransactionId, ct)
            is not null
        )
            return Result.Success();

        var subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);
        if (subscription is null)
        {
            _logger.LogWarning(
                "ActivateTenantSubscription: No subscription found for {SubId}",
                subscriptionId
            );
            return Result.Success(); // Acknowledge — prevent gateway retries
        }

        // Only activate if currently pending payment
        if (subscription.Status == SubscriptionStatus.PendingPayment)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.IsActive = true;
            subscription.PaymentGateway = gateway;
            subscription.GatewayCustomerId = gatewayCustomerId;
            subscription.GatewaySubscriptionId = gatewaySubscriptionId;
            subscription.ConcurrencyStamp = Guid.NewGuid();
        }

        // Record payment transaction
        await _transactionRepo.AddAsync(
            new PaymentTransaction
            {
                TenantId = subscription.TenantId,
                Gateway = gateway,
                GatewayTransactionId = gatewayTransactionId,
                GatewayCustomerId = gatewayCustomerId,
                Amount = amount,
                Currency = currency,
                Status = TransactionStatus.Succeeded,
                ProcessedAt = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(subscription.TenantId);

        await _publisher.Publish(
            new DomainEventNotification<SubscriptionActivatedByPaymentEvent>(
                new SubscriptionActivatedByPaymentEvent(
                    subscription.Id,
                    subscription.TenantId,
                    subscription.EditionId,
                    gatewaySubscriptionId
                )
            ),
            ct
        );

        _logger.LogInformation(
            "Tenant subscription {SubId} activated via {Gateway} for Tenant {TenantId}",
            subscriptionId,
            gateway,
            subscription.TenantId
        );

        return Result.Success();
    }

    public async Task<Result> RecordTenantRecurringPaymentAsync(
        string gatewaySubscriptionId,
        PaymentGatewayType gateway,
        string gatewayTransactionId,
        decimal amount,
        Currency currency,
        CancellationToken ct
    )
    {
        if (
            await _transactionRepo.GetByGatewayTransactionIdAsync(gatewayTransactionId, ct)
            is not null
        )
            return Result.Success();

        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(
            gatewaySubscriptionId,
            ct
        );
        if (subscription is null)
        {
            _logger.LogWarning(
                "Recurring payment could not be linked to a tenant subscription. Gateway={Gateway}, TransactionId={TransactionId}",
                gateway,
                gatewayTransactionId
            );
            return Result.Failure(
                Error.NotFound(
                    "Payment.SubscriptionNotFound",
                    "The payment could not be linked to a tenant subscription."
                )
            );
        }

        await _transactionRepo.AddAsync(
            new PaymentTransaction
            {
                TenantId = subscription.TenantId,
                Gateway = gateway,
                GatewayTransactionId = gatewayTransactionId,
                Amount = amount,
                Currency = currency,
                Status = TransactionStatus.Succeeded,
                ProcessedAt = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Recurring payment recorded: {Amount} {Currency} via {Gateway} for subscription {SubId}",
            amount,
            currency,
            gateway,
            gatewaySubscriptionId
        );

        return Result.Success();
    }

    public async Task<Result> RecordTenantPaymentFailureAsync(
        string subscriptionReference,
        PaymentGatewayType gateway,
        string gatewayTransactionId,
        decimal amount,
        Currency currency,
        string failureReason,
        CancellationToken ct
    )
    {
        if (
            await _transactionRepo.GetByGatewayTransactionIdAsync(gatewayTransactionId, ct)
            is not null
        )
            return Result.Success();

        TenantSubscription? subscription = null;
        if (Guid.TryParse(subscriptionReference, out var subscriptionId))
            subscription = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);

        subscription ??= await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(
            subscriptionReference,
            ct
        );

        if (subscription is null)
        {
            _logger.LogWarning(
                "Failed payment could not be linked to a tenant subscription. Gateway={Gateway}, TransactionId={TransactionId}",
                gateway,
                gatewayTransactionId
            );
            return Result.Success();
        }

        await _transactionRepo.AddAsync(
            new PaymentTransaction
            {
                TenantId = subscription.TenantId,
                Gateway = gateway,
                GatewayTransactionId = gatewayTransactionId,
                Amount = amount,
                Currency = currency,
                Status = TransactionStatus.Failed,
                FailureReason = SanitizeFailureReason(failureReason),
                ProcessedAt = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> CancelTenantSubscriptionAsync(
        string gatewaySubscriptionId,
        CancellationToken ct
    )
    {
        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(
            gatewaySubscriptionId,
            ct
        );
        if (subscription is null)
        {
            _logger.LogWarning(
                "Cancel: No subscription found for gateway sub {SubId}",
                gatewaySubscriptionId
            );
            return Result.Success();
        }

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.IsActive = false;
        subscription.ConcurrencyStamp = Guid.NewGuid();

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(subscription.TenantId);

        _logger.LogInformation(
            "Tenant subscription {SubId} cancelled for Tenant {TenantId}",
            subscription.Id,
            subscription.TenantId
        );

        return Result.Success();
    }

    public async Task<Result> SuspendTenantSubscriptionAsync(
        string gatewaySubscriptionId,
        int graceDays,
        CancellationToken ct
    )
    {
        var subscription = await _subscriptionRepo.GetByGatewaySubscriptionIdAsync(
            gatewaySubscriptionId,
            ct
        );
        if (subscription is null)
            return Result.Success();

        subscription.Status = SubscriptionStatus.PastDue;
        subscription.GracePeriodEndsAt = DateTime.UtcNow.AddDays(graceDays);
        subscription.ConcurrencyStamp = Guid.NewGuid();

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogWarning(
            "Tenant subscription {SubId} suspended (PastDue) for Tenant {TenantId}, grace until {GraceEnd}",
            subscription.Id,
            subscription.TenantId,
            subscription.GracePeriodEndsAt
        );

        return Result.Success();
    }

    public async Task<Result> RecordTenantRefundAsync(
        string gatewayTransactionId,
        decimal refundAmount,
        PaymentGatewayType gateway,
        CancellationToken ct
    )
    {
        return await RecordTenantRefundAsync(
            gatewayTransactionId,
            gatewayTransactionId,
            refundAmount,
            null,
            gateway,
            ct
        );
    }

    public async Task<Result> RecordTenantRefundAsync(
        string originalGatewayTransactionId,
        string refundGatewayTransactionId,
        decimal refundAmount,
        Currency? refundCurrency,
        PaymentGatewayType gateway,
        CancellationToken ct
    )
    {
        if (
            string.IsNullOrWhiteSpace(originalGatewayTransactionId)
            || string.IsNullOrWhiteSpace(refundGatewayTransactionId)
        )
        {
            return Result.Failure(
                Error.Validation(
                    "Payment.InvalidRefundIdentifiers",
                    "The refund and original payment identifiers are required."
                )
            );
        }

        var refundTransactionId = refundGatewayTransactionId + "_refund";
        if (
            await _transactionRepo.GetByGatewayTransactionIdAsync(refundTransactionId, ct)
            is not null
        )
            return Result.Success();

        var original = await _transactionRepo.GetByGatewayTransactionIdAsync(
            originalGatewayTransactionId,
            ct
        );
        if (original is null || original.Gateway != gateway || original.TenantId == Guid.Empty)
        {
            _logger.LogWarning(
                "Refund could not be linked to its original payment. Gateway={Gateway}, OriginalTransactionId={TransactionId}",
                gateway,
                originalGatewayTransactionId
            );
            return Result.Failure(
                Error.NotFound(
                    "Payment.OriginalTransactionNotFound",
                    "The refund could not be linked to its original payment."
                )
            );
        }

        if (refundCurrency.HasValue && refundCurrency.Value != original.Currency)
        {
            return Result.Failure(
                Error.Validation(
                    "Payment.RefundCurrencyMismatch",
                    "The refund currency does not match the original payment currency."
                )
            );
        }

        await _transactionRepo.AddAsync(
            new PaymentTransaction
            {
                TenantId = original.TenantId,
                Gateway = gateway,
                GatewayTransactionId = refundTransactionId,
                Amount = -Math.Abs(refundAmount),
                Currency = original.Currency,
                Status = TransactionStatus.Refunded,
                RefundedAt = DateTime.UtcNow,
                ProcessedAt = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static string SanitizeFailureReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return "Payment failed at gateway.";

        var sanitized = reason.Replace("\r", " ").Replace("\n", " ").Trim();
        return sanitized.Length <= 1000 ? sanitized : sanitized[..1000];
    }

    // ── Flow B: User ↔ Tenant ──────────────────────────────────────────────────────

    public async Task<Result> ActivateCustomerAccountSubscriptionAsync(
        Guid customerAccountSubscriptionId,
        PaymentGatewayType gateway,
        string gatewayTransactionId,
        decimal grossAmount,
        Currency currency,
        string billingCycle,
        CancellationToken ct
    )
    {
        var userSub = await _userSubRepo.GetByIdAsync(customerAccountSubscriptionId, ct);
        if (userSub is null || userSub.Status != CustomerAccountSubscriptionStatus.PendingPayment)
        {
            _logger.LogWarning(
                "CustomerAccountSubscription {Id} not found or not PendingPayment",
                customerAccountSubscriptionId
            );
            return Result.Success();
        }

        userSub.Status = CustomerAccountSubscriptionStatus.Active;
        userSub.PaymentMethod = gateway.ToString().ToLower();
        userSub.ExternalPaymentId = gatewayTransactionId;
        userSub.StartedAt = DateTime.UtcNow;
        userSub.ExpiresAt = billingCycle.ToLowerInvariant() switch
        {
            "monthly" => DateTime.UtcNow.AddMonths(1),
            "yearly" => DateTime.UtcNow.AddYears(1),
            "lifetime" => null,
            _ => DateTime.UtcNow.AddMonths(1),
        };

        _userSubRepo.Update(userSub);
        await _unitOfWork.SaveChangesAsync(ct);

        await _publisher.Publish(
            new DomainEventNotification<CustomerAccountSubscriptionActivatedByPaymentEvent>(
                new CustomerAccountSubscriptionActivatedByPaymentEvent(
                    CustomerAccountSubscriptionId: userSub.Id,
                    CustomerAccountId: userSub.CustomerAccountId,
                    TenantId: userSub.TenantId,
                    TenantPlanId: userSub.TenantPlanId,
                    PaymentIntentId: gatewayTransactionId,
                    AmountPaid: grossAmount,
                    Currency: currency.ToString(),
                    BillingCycle: billingCycle
                )
            ),
            ct
        );

        _logger.LogInformation(
            "CustomerAccountSubscription {Id} activated via {Gateway} for customer account {CustomerAccountId}",
            userSub.Id,
            gateway,
            userSub.CustomerAccountId
        );

        return Result.Success();
    }

    public async Task RecordPostBillingCommissionAsync(
        Guid tenantId,
        Guid customerAccountSubscriptionId,
        PaymentGatewayType gateway,
        string gatewayTransactionId,
        decimal grossAmount,
        Currency currency,
        CancellationToken ct
    )
    {
        var rate = await ResolveCommissionRateAsync(tenantId, ct);
        var commissionAmount = Math.Round(grossAmount * rate, 2);

        var entry = new CommissionLedgerEntry
        {
            TenantId = tenantId,
            CustomerAccountSubscriptionId = customerAccountSubscriptionId,
            Gateway = gateway,
            GatewayTransactionId = gatewayTransactionId,
            GrossAmount = grossAmount,
            CommissionRate = rate,
            CommissionAmount = commissionAmount,
            Currency = currency,
            Status = CommissionLedgerStatus.Unbilled,
        };

        await _ledgerRepo.AddAsync(entry, ct);

        _logger.LogInformation(
            "Commission ledger entry created: {Commission} ({Rate:P0} of {Gross}) for Tenant {TenantId} via {Gateway}",
            commissionAmount,
            rate,
            grossAmount,
            tenantId,
            gateway
        );
    }

    // ── Private helpers ────────────────────────────────────────────────────────────

    /// <summary>
    /// Commission rate resolution chain:
    ///   TenantStripeAccount.CommissionRate (per-tenant override)
    ///   → ConnectPlatformSettings.GlobalCommissionRate (platform DB setting)
    ///   → 0.10m (hard-coded fallback = 10%)
    /// Rate applies regardless of which gateway processed the payment.
    /// </summary>
    private async Task<decimal> ResolveCommissionRateAsync(Guid tenantId, CancellationToken ct)
    {
        // Per-tenant override (set via user UI)
        var account = await _stripeAccountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account?.CommissionRate is not null)
            return account.CommissionRate.Value;

        // Platform-wide setting (configurable via user)
        var settings = await _settingsRepo.GetAsync(ct);
        return settings?.GlobalCommissionRate ?? 0.10m;
    }
}
