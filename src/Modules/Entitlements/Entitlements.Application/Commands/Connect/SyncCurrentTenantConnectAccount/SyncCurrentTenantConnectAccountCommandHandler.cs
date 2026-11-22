using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.SyncCurrentTenantConnectAccount;
using Entitlements.Application.Queries.Connect;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Connect.SyncCurrentTenantConnectAccount;

/// <summary>
/// Manually syncs the tenant's Stripe Connect account from the Stripe API.
/// Updates: chargesEnabled, payoutsEnabled, defaultCurrency, country, disabledReason.
/// Returns a refreshed ConnectAccountResponse for immediate UI update.
///
/// Flow:
///   1. Resolve tenantId from encrypted JWT claim
///   2. Look up local TenantStripeAccount
///   3. Call Stripe API via IStripeConnectService.RetrieveAccountAsync
///   4. Patch local entity with fresh data
///   5. Save and return updated response
/// </summary>
public sealed class SyncCurrentTenantConnectAccountCommandHandler
    : IRequestHandler<SyncCurrentTenantConnectAccountCommand, Result<ConnectAccountResponse>>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IEditionRepository _editionRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IConnectPlatformSettingsRepository _settingsRepo;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ILogger<SyncCurrentTenantConnectAccountCommandHandler> _logger;

    public SyncCurrentTenantConnectAccountCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IEditionRepository editionRepo,
        ISubscriptionRepository subscriptionRepo,
        IConnectPlatformSettingsRepository settingsRepo,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ITenantInfoResolver tenantInfoResolver,
        ILogger<SyncCurrentTenantConnectAccountCommandHandler> logger
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _editionRepo = editionRepo;
        _subscriptionRepo = subscriptionRepo;
        _settingsRepo = settingsRepo;
        _enc = enc;
        _unitOfWork = unitOfWork;
        _localizer = localizer;
        _tenantInfoResolver = tenantInfoResolver;
        _logger = logger;
    }

    public async Task<Result<ConnectAccountResponse>> Handle(
        SyncCurrentTenantConnectAccountCommand request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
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

        // ── Retrieve fresh data from Stripe API ──
        ConnectAccountUpdate stripeData;
        try
        {
            stripeData = await _connectService.RetrieveAccountAsync(account.StripeAccountId, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to sync Stripe account {StripeAccountId} for tenant {TenantId}",
                account.StripeAccountId,
                tenantId
            );
            return Error.Problem(_localizer["stripeConnect.syncFailed"]);
        }

        // ── Get tracked entity for mutation ──
        var tracked = await _accountRepo.GetByIdAsync(account.Id, ct);
        if (tracked == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        // ── Patch with Stripe data ──
        tracked.ChargesEnabled = stripeData.ChargesEnabled;
        tracked.PayoutsEnabled = stripeData.PayoutsEnabled;
        tracked.DefaultCurrency = stripeData.DefaultCurrency;
        tracked.Country = stripeData.Country;

        if (tracked.ChargesEnabled && tracked.PayoutsEnabled)
        {
            tracked.OnboardingStatus = ConnectOnboardingStatus.Complete;
            tracked.OnboardingCompletedAt ??= DateTime.UtcNow;
            tracked.DisabledReason = null;
        }
        else if (!string.IsNullOrEmpty(stripeData.DisabledReason))
        {
            tracked.OnboardingStatus = ConnectOnboardingStatus.Restricted;
            tracked.DisabledReason = stripeData.DisabledReason;
        }
        else
        {
            tracked.OnboardingStatus = ConnectOnboardingStatus.Pending;
        }

        _accountRepo.Update(tracked);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Manually synced Stripe account {StripeAccountId} for tenant {TenantId} — Status: {Status}",
            tracked.StripeAccountId,
            tenantId,
            tracked.OnboardingStatus
        );

        // ── Build response ──
        var effectiveRate = await ResolveCommissionRate(tracked, tenantId, ct);
        var tenantName = tenantInfo.Name ?? "Unknown Tenant";

        return new ConnectAccountResponse(
            Id: _enc.Encrypt(tracked.Id),
            TenantId: _enc.Encrypt(tracked.TenantId),
            TenantName: tenantName,
            StripeAccountId: tracked.StripeAccountId,
            AccountType: tracked.AccountType.ToString(),
            OnboardingStatus: tracked.OnboardingStatus.ToString(),
            ChargesEnabled: tracked.ChargesEnabled,
            PayoutsEnabled: tracked.PayoutsEnabled,
            OnboardingCompletedAt: tracked.OnboardingCompletedAt,
            DisabledReason: tracked.DisabledReason,
            DefaultCurrency: tracked.DefaultCurrency,
            Country: tracked.Country,
            CommissionRate: tracked.CommissionRate,
            PayoutDelayDays: tracked.PayoutDelayDays,
            LastPayoutAt: tracked.LastPayoutAt,
            TotalPayoutsAmount: tracked.TotalPayoutsAmount,
            TotalPayoutsCount: tracked.TotalPayoutsCount,
            IsFullyOnboarded: tracked.IsFullyOnboarded,
            EffectiveCommissionRate: effectiveRate
        );
    }

    private async Task<decimal> ResolveCommissionRate(
        TenantStripeAccount account,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (account.CommissionRate.HasValue)
            return account.CommissionRate.Value;

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription != null)
        {
            var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
            if (edition?.ConnectCommissionRate.HasValue == true)
                return edition.ConnectCommissionRate.Value;
        }

        // Level 3: Platform global rate from DB singleton
        var settings = await _settingsRepo.GetAsync(ct);
        return settings?.GlobalCommissionRate ?? 0.10m;
    }
}
