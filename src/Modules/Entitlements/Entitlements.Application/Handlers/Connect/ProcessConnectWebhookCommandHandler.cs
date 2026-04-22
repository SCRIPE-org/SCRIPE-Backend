using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Handlers.Connect;

/// <summary>
/// Processes Stripe Connect webhook events.
/// Handles: account.updated (KYC sync), payout.paid (stats tracking).
/// </summary>
public sealed class ProcessConnectWebhookCommandHandler
    : ICommandHandler<ProcessConnectWebhookCommand>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IConnectPlatformSettingsRepository _settingsRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _localizer;
    private readonly ILogger<ProcessConnectWebhookCommandHandler> _logger;

    public ProcessConnectWebhookCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IPlatformCommissionRepository commissionRepo,
        IConnectPlatformSettingsRepository settingsRepo,
        IStripeConnectService connectService,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<ProcessConnectWebhookCommandHandler> logger
    )
    {
        _accountRepo = accountRepo;
        _commissionRepo = commissionRepo;
        _settingsRepo = settingsRepo;
        _connectService = connectService;
        _unitOfWork = unitOfWork;
        _localizer = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(
        ProcessConnectWebhookCommand request,
        CancellationToken ct
    )
    {
        var webhookEvent = _connectService.VerifyAndParseWebhook(
            request.StripeEventJson,
            request.StripeSignature
        );

        if (webhookEvent == null)
            return Error.Validation(_localizer["stripeConnect.invalidWebhookSignature"]);

        _logger.LogInformation(
            "Processing Connect webhook: {EventType} ({EventId})",
            webhookEvent.EventType, webhookEvent.EventId
        );

        if (webhookEvent.AccountUpdate != null)
            return await HandleAccountUpdated(webhookEvent.AccountUpdate, ct);

        if (webhookEvent.PayoutEvent != null)
            return await HandlePayoutPaid(webhookEvent.PayoutEvent, ct);

        if (webhookEvent.PaymentIntentEvent != null)
            return await HandlePaymentIntentSucceeded(webhookEvent.PaymentIntentEvent, ct);

        // Acknowledge unknown events (Stripe best practice)
        return Result.Success();
    }

    private async Task<Result> HandleAccountUpdated(ConnectAccountUpdate update, CancellationToken ct)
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
        if (tracked == null) return Result.Success();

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
            update.StripeAccountId, tracked.OnboardingStatus
        );

        return Result.Success();
    }

    private async Task<Result> HandlePayoutPaid(ConnectPayoutEvent payoutEvent, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(payoutEvent.ConnectedAccountId))
            return Result.Success();

        var account = await _accountRepo.GetByStripeAccountIdAsync(payoutEvent.ConnectedAccountId, ct);
        if (account == null) return Result.Success();

        var tracked = await _accountRepo.GetByIdAsync(account.Id, ct);
        if (tracked == null) return Result.Success();

        // Convert from Stripe's smallest unit (cents) to decimal
        tracked.TotalPayoutsAmount += payoutEvent.AmountInCents / 100m;
        tracked.TotalPayoutsCount += 1;
        tracked.LastPayoutAt = DateTime.UtcNow;

        _accountRepo.Update(tracked);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Recorded payout of {Amount} for Stripe account {StripeAccountId}",
            payoutEvent.AmountInCents / 100m, payoutEvent.ConnectedAccountId
        );

        return Result.Success();
    }

    /// <summary>
    /// payment_intent.succeeded on a Connected Account.
    /// Records a PlatformCommission row using the application_fee_amount from Stripe.
    /// Idempotent — uses PaymentIntentId to deduplicate.
    /// </summary>
    private async Task<Result> HandlePaymentIntentSucceeded(
        ConnectPaymentIntentEvent piEvent,
        CancellationToken ct
    )
    {
        if (string.IsNullOrEmpty(piEvent.ConnectedAccountId) ||
            string.IsNullOrEmpty(piEvent.PaymentIntentId))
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

        // Determine commission rate: per-tenant override > global DB setting > config fallback
        var commissionRate = account.CommissionRate
            ?? (await _settingsRepo.GetAsync(ct))?.GlobalCommissionRate
            ?? _connectService.GetDefaultCommissionRate();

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

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Commission recorded: {Commission} of {Gross} ({Rate:P0}) for tenant {TenantId} (PI: {PaymentIntentId})",
            commissionAmount, grossAmount, commissionRate, account.TenantId, piEvent.PaymentIntentId
        );

        return Result.Success();
    }
}
