// FILE-EXCEPTION: file length
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Events;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Connect.ProcessConnectWebhook;

/// <summary>
/// Processes Stripe Connect webhook events.
/// Handles: account.updated (KYC sync), payout.paid (stats tracking),
///          payment_intent.succeeded (commission recording + CustomerAccountSubscription activation).
/// </summary>
public sealed class ProcessConnectWebhookCommandHandler
    : IRequestHandler<ProcessConnectWebhookCommand, Result>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IConnectCommissionRateResolver _rateResolver;
    private readonly ICustomerAccountSubscriptionRepository _userSubRepo;
    private readonly IStripeEventLogRepository _stripeEventLogRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;

    private readonly ILocalizer _localizer;
    private readonly ILogger<ProcessConnectWebhookCommandHandler> _logger;
    private readonly IRlsElevationScope? _rlsElevation;

    public ProcessConnectWebhookCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IPlatformCommissionRepository commissionRepo,
        IConnectCommissionRateResolver rateResolver,
        ICustomerAccountSubscriptionRepository userSubRepo,
        IStripeEventLogRepository stripeEventLogRepo,
        IStripeConnectService connectService,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork unitOfWork,
        IPublisher publisher,
        ILocalizer localizer,
        ILogger<ProcessConnectWebhookCommandHandler> logger,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _accountRepo = accountRepo;
        _commissionRepo = commissionRepo;
        _rateResolver = rateResolver;
        _userSubRepo = userSubRepo;
        _stripeEventLogRepo = stripeEventLogRepo;
        _connectService = connectService;
        _enc = enc;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _localizer = localizer;
        _logger = logger;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result> Handle(ProcessConnectWebhookCommand request, CancellationToken ct)
    {
        var webhookEvent = _connectService.VerifyAndParseWebhook(
            request.StripeEventJson,
            request.StripeSignature
        );

        if (webhookEvent == null)
            return Error.Validation(_localizer["stripeConnect.invalidWebhookSignature"]);

        // Elevate strictly AFTER HMAC signature verification succeeds (parity with Stripe & Paymob).
        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.WebhookIngress,
            "ProcessConnectWebhookCommandHandler.Handle"
        );

        _logger.LogInformation(
            "Processing Connect webhook: {EventType} ({EventId})",
            webhookEvent.EventType,
            webhookEvent.EventId
        );

        if (webhookEvent.AccountUpdate != null)
            return await HandleAccountUpdated(webhookEvent.AccountUpdate, ct);

        if (webhookEvent.PayoutEvent != null)
            return await HandlePayoutPaid(webhookEvent.EventId, webhookEvent.PayoutEvent, ct);

        if (webhookEvent.PaymentIntentEvent != null)
            return await HandlePaymentIntentSucceeded(webhookEvent.PaymentIntentEvent, ct);

        // Acknowledge unknown events (Stripe best practice)
        return Result.Success();
    }

    private async Task<Result> HandleAccountUpdated(
        ConnectAccountUpdate update,
        CancellationToken ct
    )
    {
        var account = await _accountRepo.GetByStripeAccountIdAsync(update.StripeAccountId, ct);
        if (account == null)
        {
            _logger.LogWarning(
                "Received account.updated for unknown Stripe account {StripeAccountId}",
                update.StripeAccountId
            );
            return Result.Success();
        }

        // Re-fetch tracked for mutation
        var tracked = await _accountRepo.GetByIdAsync(account.Id, ct);
        if (tracked == null)
            return Result.Success();

        tracked.ChargesEnabled = update.ChargesEnabled;
        tracked.PayoutsEnabled = update.PayoutsEnabled;
        tracked.DefaultCurrency = update.DefaultCurrency;
        tracked.Country = update.Country;

        if (tracked.ChargesEnabled && tracked.PayoutsEnabled)
        {
            tracked.OnboardingStatus = ConnectOnboardingStatus.Complete;
            tracked.OnboardingCompletedAt ??= DateTime.UtcNow;
            tracked.DisabledReason = null;
        }
        else if (!string.IsNullOrEmpty(update.DisabledReason))
        {
            tracked.OnboardingStatus = ConnectOnboardingStatus.Restricted;
            tracked.DisabledReason = update.DisabledReason;
        }
        else
        {
            tracked.OnboardingStatus = ConnectOnboardingStatus.Pending;
        }

        _accountRepo.Update(tracked);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Updated Connect account {StripeAccountId} status to {Status}",
            update.StripeAccountId,
            tracked.OnboardingStatus
        );

        return Result.Success();
    }

    /// <summary>
    /// payout.paid — accumulates lifetime payout stats on the Connect account.
    /// Idempotent — Stripe redelivers webhooks at-least-once, and this mutation is a
    /// running total (not an upsert-by-key), so a replayed delivery would otherwise
    /// double-count the payout. Guarded via StripeEventLog, mirroring the dedup gate
    /// ProcessStripeWebhookCommandHandler uses for the primary Stripe webhook stream.
    /// </summary>
    private async Task<Result> HandlePayoutPaid(
        string stripeEventId,
        ConnectPayoutEvent payoutEvent,
        CancellationToken ct
    )
    {
        if (await _stripeEventLogRepo.ExistsAsync(stripeEventId, ct))
        {
            _logger.LogInformation(
                "Duplicate payout.paid webhook skipped — Stripe event {StripeEventId} already processed",
                stripeEventId
            );
            return Result.Success();
        }

        if (string.IsNullOrEmpty(payoutEvent.ConnectedAccountId))
            return Result.Success();

        var account = await _accountRepo.GetByStripeAccountIdAsync(
            payoutEvent.ConnectedAccountId,
            ct
        );
        if (account == null)
            return Result.Success();

        var tracked = await _accountRepo.GetByIdAsync(account.Id, ct);
        if (tracked == null)
            return Result.Success();

        // Convert from Stripe's smallest unit (cents) to decimal
        tracked.TotalPayoutsAmount += payoutEvent.AmountInCents / 100m;
        tracked.TotalPayoutsCount += 1;
        tracked.LastPayoutAt = DateTime.UtcNow;

        _accountRepo.Update(tracked);

        await _stripeEventLogRepo.AddAsync(
            new StripeEventLog
            {
                Id = Guid.NewGuid(),
                StripeEventId = stripeEventId,
                EventType = "payout.paid",
                Status = "Completed",
                AttemptCount = 1,
                SafeMetadataJson = "{}",
                ProcessedAt = DateTime.UtcNow,
                IsActive = true,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Recorded payout of {Amount} for Stripe account {StripeAccountId}",
            payoutEvent.AmountInCents / 100m,
            payoutEvent.ConnectedAccountId
        );

        return Result.Success();
    }

    /// <summary>
    /// payment_intent.succeeded on a Connected Account.
    /// Records a PlatformCommission row using the application_fee_amount from Stripe.
    /// Then checks metadata for scr_user_sub_id — if found, activates the CustomerAccountSubscription.
    /// Idempotent — uses PaymentIntentId to deduplicate.
    /// </summary>
    private async Task<Result> HandlePaymentIntentSucceeded(
        ConnectPaymentIntentEvent piEvent,
        CancellationToken ct
    )
    {
        if (
            string.IsNullOrEmpty(piEvent.ConnectedAccountId)
            || string.IsNullOrEmpty(piEvent.PaymentIntentId)
        )
            return Result.Success();

        // Idempotency: skip if already recorded
        var existing = await _commissionRepo.GetByPaymentIntentIdAsync(piEvent.PaymentIntentId, ct);
        if (existing != null)
        {
            _logger.LogInformation(
                "Duplicate payment_intent.succeeded skipped — commission already recorded for PI {PaymentIntentId}",
                piEvent.PaymentIntentId
            );
            return Result.Success();
        }

        // Resolve tenant from the connected account
        var account = await _accountRepo.GetByStripeAccountIdAsync(piEvent.ConnectedAccountId, ct);
        if (account == null)
        {
            _logger.LogWarning(
                "payment_intent.succeeded: No tenant found for Stripe account {AccountId} — skipping commission",
                piEvent.ConnectedAccountId
            );
            return Result.Success();
        }

        // Determine commission rate via the shared 3-level resolver (tenant override > edition > global DB setting > fallback) —
        // must match GetConnectAccountQueryHandler.ResolveCommissionRate exactly, or the ledger disagrees with the tenant's dashboard.
        var commissionRate = await _rateResolver.ResolveAsync(account, account.TenantId, ct);

        var grossAmount = piEvent.AmountInCents / 100m;
        var commissionAmount = piEvent.ApplicationFeeInCents / 100m; // actual fee charged
        var netAmount = grossAmount - commissionAmount;

        var commission = new PlatformCommission
        {
            Id = Guid.NewGuid(),
            TenantId = account.TenantId,
            TenantStripeAccountId = account.Id,
            StripePaymentIntentId = piEvent.PaymentIntentId,
            GrossAmount = grossAmount,
            CommissionRate = commissionRate,
            CommissionAmount = commissionAmount,
            NetAmount = netAmount,
            Currency = piEvent.Currency.ToLowerInvariant(),
            Status = CommissionStatus.Collected,
            CollectedAt = DateTime.UtcNow,
        };

        await _commissionRepo.AddAsync(commission, ct);

        // Update tenant lifetime totals
        var tracked = await _accountRepo.GetByIdAsync(account.Id, ct);
        if (tracked != null)
        {
            tracked.TotalPayoutsAmount += grossAmount;
            _accountRepo.Update(tracked);
        }

        // ── Tier 2: Activate CustomerAccountSubscription if metadata contains scr_user_sub_id ──
        const string userSubKey = "scr_user_sub_id";
        if (
            piEvent.Metadata.TryGetValue(userSubKey, out var userSubIdStr)
            && !string.IsNullOrWhiteSpace(userSubIdStr)
        )
        {
            // The value is an AES-encrypted Guid from the self-subscribe endpoint.
            // Use TryDecrypt (returns null on failure) with raw Guid fallback for dev/test.
            var userSubId = _enc.TryDecrypt(userSubIdStr) ?? Guid.Empty;

            // Fallback: try raw Guid parse (for dev/test scenarios with unencrypted IDs)
            if (userSubId == Guid.Empty && !Guid.TryParse(userSubIdStr, out userSubId))
            {
                _logger.LogWarning(
                    "Failed to decrypt/parse scr_user_sub_id '{EncryptedValue}' — skipping activation",
                    userSubIdStr
                );
                userSubId = Guid.Empty;
            }

            if (userSubId != Guid.Empty)
            {
                var userSub = await _userSubRepo.GetByIdAsync(userSubId, ct);
                if (
                    userSub != null
                    && userSub.TenantId == account.TenantId
                    && userSub.Status == CustomerAccountSubscriptionStatus.PendingPayment
                )
                {
                    commission.CustomerAccountSubscriptionId = userSub.Id;

                    userSub.Status = CustomerAccountSubscriptionStatus.Active;
                    userSub.PaymentMethod = "stripe_connect";
                    userSub.ExternalPaymentId = piEvent.PaymentIntentId;
                    userSub.StartedAt = DateTime.UtcNow;

                    // Resolve billing cycle from metadata to set expiry
                    var billingCycle = piEvent.Metadata.GetValueOrDefault(
                        "scripeBillingCycle",
                        "Monthly"
                    );
                    userSub.ExpiresAt = billingCycle.ToLowerInvariant() switch
                    {
                        "monthly" => DateTime.UtcNow.AddMonths(1),
                        "yearly" => DateTime.UtcNow.AddYears(1),
                        "lifetime" => null,
                        _ => DateTime.UtcNow.AddMonths(1),
                    };

                    _userSubRepo.Update(userSub);

                    _logger.LogInformation(
                        "CustomerAccountSubscription {Id} activated for customer account {CustomerAccountId} — PI: {PaymentIntentId}, Cycle: {BillingCycle}",
                        userSub.Id,
                        userSub.CustomerAccountId,
                        piEvent.PaymentIntentId,
                        billingCycle
                    );

                    // ── Publish event to trigger confirmation email with PDF receipt ──
                    await _publisher.Publish(
                        new DomainEventNotification<CustomerAccountSubscriptionActivatedByPaymentEvent>(
                            new CustomerAccountSubscriptionActivatedByPaymentEvent(
                                CustomerAccountSubscriptionId: userSub.Id,
                                CustomerAccountId: userSub.CustomerAccountId,
                                TenantId: userSub.TenantId,
                                TenantPlanId: userSub.TenantPlanId,
                                PaymentIntentId: piEvent.PaymentIntentId,
                                AmountPaid: grossAmount,
                                Currency: piEvent.Currency,
                                BillingCycle: billingCycle
                            )
                        ),
                        ct
                    );
                }
                else
                {
                    _logger.LogWarning(
                        "CustomerAccountSubscription {Id} not found, belongs to a different tenant, or is not in PendingPayment status — skipping activation",
                        userSubId
                    );
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Commission recorded: {Commission} of {Gross} ({Rate:P0}) for tenant {TenantId} (PI: {PaymentIntentId})",
            commissionAmount,
            grossAmount,
            commissionRate,
            account.TenantId,
            piEvent.PaymentIntentId
        );

        return Result.Success();
    }
}
