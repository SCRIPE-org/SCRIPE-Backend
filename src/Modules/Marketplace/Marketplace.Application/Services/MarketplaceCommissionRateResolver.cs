using Core.Application.Abstractions;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;

namespace Marketplace.Application.Services;

/// <summary>
/// Resolves the effective commission rate for a marketplace developer's payout.
///
/// Resolution chain (highest priority first):
///   1. DeveloperProfile.CommissionRateOverride -- an individually-negotiated deal.
///   2. Marketplace.CommissionRatePercent edition feature, keyed off the developer's own
///      TENANT's current edition (a plan perk -- e.g. a top-tier edition takes a smaller
///      cut). Read via IFeatureChecker.GetLimitAsync, which returns -1 when the edition
///      doesn't set an override; -1 falls through to the next tier.
///   3. MarketplaceCommissionSettings.GlobalCommissionRate -- the platform default,
///      admin-configurable without a deploy.
///   4. 0.20m hardcoded fallback, only reachable if the settings singleton is somehow
///      missing (self-heals on next admin update; see UpdateMarketplaceCommissionRateCommandHandler).
/// </summary>
public sealed class MarketplaceCommissionRateResolver
{
    private const decimal HardcodedFallbackRate = 0.20m;

    private readonly IFeatureChecker _featureChecker;
    private readonly IMarketplaceCommissionSettingsRepository _settingsRepo;

    public MarketplaceCommissionRateResolver(
        IFeatureChecker featureChecker,
        IMarketplaceCommissionSettingsRepository settingsRepo
    )
    {
        _featureChecker = featureChecker;
        _settingsRepo = settingsRepo;
    }

    /// <summary>
    /// Resolves the effective rate (0.00-1.00) for a payout to <paramref name="developerTenantId"/>.
    /// </summary>
    public async Task<decimal> ResolveRateAsync(
        Guid developerTenantId,
        decimal? developerOverride,
        CancellationToken ct = default
    )
    {
        if (developerOverride.HasValue)
            return developerOverride.Value;

        var editionPercent = await _featureChecker.GetLimitAsync(
            developerTenantId,
            "Marketplace.CommissionRatePercent",
            ct
        );
        if (editionPercent >= 0)
            return Math.Clamp(editionPercent, 0, 100) / 100m;

        var settings = await _settingsRepo.GetAsync(ct);
        return settings?.GlobalCommissionRate ?? HardcodedFallbackRate;
    }
}
