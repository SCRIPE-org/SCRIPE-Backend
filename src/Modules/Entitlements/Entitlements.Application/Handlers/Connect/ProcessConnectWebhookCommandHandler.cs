using Core.Application.Common;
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
    private readonly IStripeConnectService _connectService;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILogger<ProcessConnectWebhookCommandHandler> _logger;

    public ProcessConnectWebhookCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger<ProcessConnectWebhookCommandHandler> logger
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _unitOfWork = unitOfWork;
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
            return Error.Validation("Invalid webhook signature.");

        _logger.LogInformation(
            "Processing Connect webhook: {EventType} ({EventId})",
            webhookEvent.EventType, webhookEvent.EventId
        );

        if (webhookEvent.AccountUpdate != null)
            return await HandleAccountUpdated(webhookEvent.AccountUpdate, ct);

        if (webhookEvent.PayoutEvent != null)
            return await HandlePayoutPaid(webhookEvent.PayoutEvent, ct);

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
}
