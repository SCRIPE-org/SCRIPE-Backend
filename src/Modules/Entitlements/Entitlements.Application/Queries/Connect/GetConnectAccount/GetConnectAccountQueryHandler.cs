using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Queries.Connect.GetConnectAccount;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;

using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Connect.GetConnectAccount;

/// <summary>
/// Returns the Stripe Connect account status for a tenant.
/// </summary>
public sealed class GetConnectAccountQueryHandler
    : IRequestHandler<GetConnectAccountQuery, Result<ConnectAccountResponse>>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEditionRepository _editionRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IConnectPlatformSettingsRepository _settingsRepo;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;

    public GetConnectAccountQueryHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IIdEncryptionService idEncryption,
        IEditionRepository editionRepo,
        ISubscriptionRepository subscriptionRepo,
        IConnectPlatformSettingsRepository settingsRepo,
        ILocalizer localizer,
        ITenantInfoResolver tenantInfoResolver
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _idEncryption = idEncryption;
        _editionRepo = editionRepo;
        _subscriptionRepo = subscriptionRepo;
        _settingsRepo = settingsRepo;
        _localizer = localizer;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<ConnectAccountResponse>> Handle(
        GetConnectAccountQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        var account = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        var effectiveRate = await ResolveCommissionRate(account, tenantId, ct);
        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(account.TenantId, ct);
        var tenantName = tenantInfo?.Name ?? "Unknown Tenant";

        return new ConnectAccountResponse(
            Id: _idEncryption.Encrypt(account.Id),
            TenantId: _idEncryption.Encrypt(account.TenantId),
            TenantName: tenantName,
            StripeAccountId: account.StripeAccountId,
            AccountType: account.AccountType.ToString(),
            OnboardingStatus: account.OnboardingStatus.ToString(),
            ChargesEnabled: account.ChargesEnabled,
            PayoutsEnabled: account.PayoutsEnabled,
            OnboardingCompletedAt: account.OnboardingCompletedAt,
            DisabledReason: account.DisabledReason,
            DefaultCurrency: account.DefaultCurrency,
            Country: account.Country,
            CommissionRate: account.CommissionRate,
            PayoutDelayDays: account.PayoutDelayDays,
            LastPayoutAt: account.LastPayoutAt,
            TotalPayoutsAmount: account.TotalPayoutsAmount,
            TotalPayoutsCount: account.TotalPayoutsCount,
            IsFullyOnboarded: account.IsFullyOnboarded,
            EffectiveCommissionRate: effectiveRate
        );
    }

    /// <summary>
    /// Resolves the effective commission rate using the 3-level hierarchy:
    /// TenantOverride → EditionRate → DB GlobalCommissionRate → 0.10m fallback
    /// </summary>
    private async Task<decimal> ResolveCommissionRate(
        TenantStripeAccount account,
        Guid tenantId,
        CancellationToken ct
    )
    {
        // Level 1: Tenant override
        if (account.CommissionRate.HasValue)
            return account.CommissionRate.Value;

        // Level 2: Edition-level rate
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
