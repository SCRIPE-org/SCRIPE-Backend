using Core.Application.Abstractions;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// User-level feature checker for Tier 2 (User Plan) feature gating.
///
/// Resolution chain:
/// 1. UserPlanOverride (per-user override) — highest priority
/// 2. TenantPlanFeature (plan-level feature) — standard
/// 3. ModuleFeatureDefinition.DefaultValue — fallback
///
/// Thread-safe implementation using scoped DbContext from service factory.
/// </summary>
public class UserFeatureChecker : IUserFeatureChecker
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<UserFeatureChecker> _logger;

    public UserFeatureChecker(
        IServiceScopeFactory scopeFactory,
        ILogger<UserFeatureChecker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<bool> IsEnabledAsync(
        Guid userId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default)
    {
        var resolution = await ResolveAsync(userId, tenantId, featureKey, ct);
        return bool.TryParse(resolution.Value, out var result) && result;
    }

    public async Task<int> GetLimitAsync(
        Guid userId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default)
    {
        var resolution = await ResolveAsync(userId, tenantId, featureKey, ct);
        if (int.TryParse(resolution.Value, out var limit))
            return limit;
        return -1; // Unlimited by default
    }

    public async Task<UserFeatureResolution> ResolveAsync(
        Guid userId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();

        // 1. Check user-level override (highest priority)
        var userOverride = await db.UserPlanOverrides
            .AsNoTracking()
            .FirstOrDefaultAsync(o =>
                    o.UserId == userId &&
                    o.TenantId == tenantId &&
                    o.FeatureKey == featureKey &&
                    (o.ExpiresAt == null || o.ExpiresAt > DateTime.UtcNow),
                ct);

        if (userOverride != null)
        {
            _logger.LogDebug(
                "Feature {FeatureKey} resolved via UserPlanOverride for user {UserId}: {Value}",
                featureKey, userId, userOverride.Value);
            return new UserFeatureResolution(
                userOverride.Value,
                "UserPlanOverride",
                null,
                userOverride.ExpiresAt);
        }

        // 2. Check plan-level feature (via user's active subscription)
        var planResult = await db.UserSubscriptions
            .AsNoTracking()
            .Where(s =>
                s.UserId == userId &&
                s.TenantId == tenantId &&
                s.Status == Domain.Entities.SubscriptionStatus.Active)
            .Select(s => new
            {
                PlanName = s.TenantPlan.Name,
                Feature = s.TenantPlan.Features
                    .Where(f => f.FeatureKey == featureKey && f.IsIncluded)
                    .Select(f => f.Value)
                    .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(f => f.Feature != null, ct);

        if (planResult?.Feature != null)
        {
            _logger.LogDebug(
                "Feature {FeatureKey} resolved via TenantPlan '{PlanName}' for user {UserId}: {Value}",
                featureKey, planResult.PlanName, userId, planResult.Feature);
            return new UserFeatureResolution(
                planResult.Feature,
                "UserPlan",
                planResult.PlanName,
                null);
        }

        // 3. Check module feature definition default
        var defaultDef = await db.ModuleFeatureDefinitions
            .AsNoTracking()
            .Where(f => f.Key == featureKey)
            .Select(f => f.DefaultValue)
            .FirstOrDefaultAsync(ct);

        var defaultValue = defaultDef ?? "false";

        _logger.LogDebug(
            "Feature {FeatureKey} resolved via TenantDefault for user {UserId}: {Value}",
            featureKey, userId, defaultValue);

        return new UserFeatureResolution(
            defaultValue,
            "TenantDefault",
            null,
            null);
    }
}
