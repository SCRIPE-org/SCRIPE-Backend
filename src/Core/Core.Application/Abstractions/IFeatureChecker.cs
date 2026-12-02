namespace Core.Application.Abstractions;

/// <summary>
/// Edition-based feature checker for tenant-scoped feature gating.
/// Evaluates whether a feature/limit is available for a given tenant based on their Edition.
///
/// Default implementation (NoOpFeatureChecker) returns true/unlimited for all checks,
/// so the system works identically when the Entitlements module is not deployed.
///
/// (e.g., appsettings.json toggles for menu items). IFeatureChecker is for Edition-driven
/// business feature gating evaluated at runtime via TenantSubscription → Edition → EditionFeature.
/// </summary>
public interface IFeatureChecker
{
    /// <summary>
    /// Check if a boolean feature is enabled for a tenant based on their Edition.
    /// Returns true if Entitlements module is not deployed (no-op default).
    /// </summary>
    /// <param name="tenantId">The tenant to check against</param>
    /// <param name="featureName">Feature name (e.g. "Chat.Enabled", "HR.Enabled")</param>
    /// <param name="ct">Cancellation token</param>
    Task<bool> IsEnabledAsync(Guid tenantId, string featureName, CancellationToken ct = default);

    /// <summary>
    /// Get numeric limit for a tenant based on their Edition.
    /// Returns -1 (unlimited) if not configured or Entitlements is not deployed.
    /// </summary>
    /// <param name="tenantId">The tenant to check against</param>
    /// <param name="featureName">Feature name (e.g. "Identity.MaxAdminsPerTenant")</param>
    /// <param name="ct">Cancellation token</param>
    Task<int> GetLimitAsync(Guid tenantId, string featureName, CancellationToken ct = default);

    /// <summary>
    /// Get the tier level of a tenant's active edition.
    /// Used for hierarchical theme/feature gating (higher tiers inherit lower tier access).
    /// Returns 0 (free tier) if Entitlements module is not deployed or tenant has no subscription.
    /// </summary>
    /// <param name="tenantId">The tenant to resolve tier level for</param>
    /// <param name="ct">Cancellation token</param>
    Task<int> GetTenantTierLevelAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Evaluates multiple boolean feature flags for a tenant in a single pass,
    /// returning the subset of flag names that are enabled (<c>"true"</c>).
    /// </summary>
    /// <param name="tenantId">The tenant to evaluate feature flags for.</param>
    /// <param name="featureNames">Collection of feature flag names to evaluate.</param>
    /// <param name="ct">Cancellation token.</param>
    async Task<IReadOnlySet<string>> GetEnabledFlagsAsync(
        Guid tenantId,
        IReadOnlyCollection<string> featureNames,
        CancellationToken ct = default
    )
    {
        var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var flag in featureNames)
        {
            if (!string.IsNullOrWhiteSpace(flag) && await IsEnabledAsync(tenantId, flag, ct))
            {
                enabled.Add(flag);
            }
        }

        return enabled;
    }
}
