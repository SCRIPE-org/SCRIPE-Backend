using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.RefreshOnboardingLink;
using Entitlements.Application.Exceptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Connect.RefreshOnboardingLink;

/// <summary>
/// Generates a fresh onboarding link for a tenant whose link has expired.
/// Also syncs live account status from Stripe to self-heal missed webhooks.
/// Catches StripeConnectException to return proper Result.Fail (OWASP A07).
/// </summary>
public sealed class RefreshOnboardingLinkCommandHandler
    : IRequestHandler<RefreshOnboardingLinkCommand, Result<string>>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ILogger<RefreshOnboardingLinkCommandHandler> _logger;

    public RefreshOnboardingLinkCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ITenantInfoResolver tenantInfoResolver,
        ILogger<RefreshOnboardingLinkCommandHandler> logger
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _localizer = localizer;
        _tenantInfoResolver = tenantInfoResolver;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        RefreshOnboardingLinkCommand request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
        if (tenantInfo == null)
            return Error.NotFound(ErrorCodes.NotFound, _localizer["stripeConnect.tenantNotFound"]);
        if (tenantInfo.IsInternal)
            return Error.Forbidden(
                "connect.internalTenantNotEligible",
                _localizer["stripeConnect.internalTenantNotEligible"]
            );

        var account = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        // ── Self-heal: sync live status from Stripe (handles missed webhooks) ──
        try
        {
            var liveStatus = await _connectService.RetrieveAccountAsync(
                account.StripeAccountId,
                ct
            );

            var tracked = await _accountRepo.GetByIdAsync(account.Id, ct);
            if (tracked != null)
            {
                tracked.ChargesEnabled = liveStatus.ChargesEnabled;
                tracked.PayoutsEnabled = liveStatus.PayoutsEnabled;
                tracked.DefaultCurrency = liveStatus.DefaultCurrency;
                tracked.Country = liveStatus.Country;

                if (tracked.ChargesEnabled && tracked.PayoutsEnabled)
                {
                    tracked.OnboardingStatus = ConnectOnboardingStatus.Complete;
                    tracked.OnboardingCompletedAt ??= DateTime.UtcNow;
                    tracked.DisabledReason = null;
                }
                else if (!string.IsNullOrEmpty(liveStatus.DisabledReason))
                {
                    tracked.OnboardingStatus = ConnectOnboardingStatus.Restricted;
                    tracked.DisabledReason = liveStatus.DisabledReason;
                }
                else
                {
                    tracked.OnboardingStatus = ConnectOnboardingStatus.Pending;
                }

                _accountRepo.Update(tracked);
                await _unitOfWork.SaveChangesAsync(ct);

                _logger.LogInformation(
                    "Synced Stripe account {StripeAccountId} status: Charges={Charges}, Payouts={Payouts}, Status={Status}",
                    account.StripeAccountId,
                    tracked.ChargesEnabled,
                    tracked.PayoutsEnabled,
                    tracked.OnboardingStatus
                );

                // If now fully onboarded, no need for another onboarding link
                if (tracked.IsFullyOnboarded)
                    return Error.Conflict(_localizer["stripeConnect.alreadyOnboarded"]);
            }
        }
        catch (StripeConnectException ex)
        {
            _logger.LogWarning(
                ex,
                "Could not sync Stripe account {StripeAccountId} status — continuing with link refresh",
                account.StripeAccountId
            );
        }

        // Re-check original state for non-synced path
        if (account.IsFullyOnboarded)
            return Error.Conflict(_localizer["stripeConnect.alreadyOnboarded"]);

        try
        {
            var url = await _connectService.CreateOnboardingLinkAsync(account.StripeAccountId, ct);

            _logger.LogInformation(
                "Refreshed onboarding link for Stripe account {StripeAccountId} (Tenant {TenantId})",
                account.StripeAccountId,
                tenantId
            );

            return url;
        }
        catch (StripeConnectException ex)
        {
            _logger.LogError(
                ex,
                "Stripe Connect error refreshing onboarding link for {StripeAccountId}: {ErrorCode}",
                account.StripeAccountId,
                ex.ErrorCode
            );
            return Error.Problem(_localizer["stripeConnect.apiError"]);
        }
    }
}
