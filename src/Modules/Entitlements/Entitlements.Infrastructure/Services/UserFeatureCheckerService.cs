using Core.Application.Abstractions;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Checks feature access for an end-user based on their active CustomerAccountSubscription to a TenantPlan.
///
/// This replaces the Core no-op IUserFeatureChecker when the Entitlements module is loaded.
/// Uses a lightweight per-request scoped DbContext query — no caching needed for user-level checks
/// as they are already gated by the TenantPlan feature list (small, fast lookup).
/// </summary>
public sealed class UserFeatureCheckerService : IUserFeatureChecker
{
    private readonly EntitlementsDbContext _db;

    public UserFeatureCheckerService(EntitlementsDbContext db)
    {
        _db = db;
    }

    public async Task<bool> HasFeatureAsync(
        Guid customerAccountId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default
    )
    {
        var value = await GetFeatureValueAsync(customerAccountId, tenantId, featureKey, ct);
        return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<string?> GetFeatureValueAsync(
        Guid customerAccountId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default
    )
    {
        // Single join query: CustomerAccountSubscription → TenantPlan → TenantPlanFeature → TenantFeatureDefinition
        return await _db.Set<CustomerAccountSubscription>()
            .AsNoTracking()
            .Where(s =>
                s.CustomerAccountId == customerAccountId
                && s.TenantId == tenantId
                && !s.IsDeleted
                && (
                    s.Status == CustomerAccountSubscriptionStatus.Active
                    || s.Status == CustomerAccountSubscriptionStatus.Trial
                    || s.Status == CustomerAccountSubscriptionStatus.Free
                )
                &&
                // Runtime failsafe: deny access if subscription has passed ExpiresAt,
                // even before the reconciliation job has had a chance to flip the status.
                // Lifetime/Free plans have ExpiresAt == null → always pass this check.
                (!s.ExpiresAt.HasValue || s.ExpiresAt > DateTime.UtcNow)
            )
            .SelectMany(s =>
                _db.Set<TenantPlanFeature>()
                    .AsNoTracking()
                    .Where(f => f.TenantPlanId == s.TenantPlanId)
                    .Join(
                        _db.Set<TenantFeatureDefinition>()
                            .AsNoTracking()
                            .Where(d => d.Key == featureKey),
                        f => f.TenantFeatureDefinitionId,
                        d => d.Id,
                        (f, d) => f.Value
                    )
            )
            .FirstOrDefaultAsync(ct);
    }

    public async Task<int> GetNumericLimitAsync(
        Guid customerAccountId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default
    )
    {
        var value = await GetFeatureValueAsync(customerAccountId, tenantId, featureKey, ct);
        if (string.IsNullOrWhiteSpace(value))
            return 0;

        return int.TryParse(value, out var parsed) ? parsed : 0;
    }
}
