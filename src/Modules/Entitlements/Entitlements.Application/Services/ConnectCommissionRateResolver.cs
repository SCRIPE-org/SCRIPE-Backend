using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Services;

/// <summary>
/// Default <see cref="IConnectCommissionRateResolver"/> implementation.
/// </summary>
public sealed class ConnectCommissionRateResolver : IConnectCommissionRateResolver
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IConnectPlatformSettingsRepository _settingsRepo;

    public ConnectCommissionRateResolver(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IConnectPlatformSettingsRepository settingsRepo
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _settingsRepo = settingsRepo;
    }

    public async Task<decimal> ResolveAsync(
        TenantStripeAccount account,
        Guid tenantId,
        CancellationToken ct = default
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
