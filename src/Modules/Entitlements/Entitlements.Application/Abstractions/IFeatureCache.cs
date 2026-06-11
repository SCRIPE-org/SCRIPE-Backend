

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Abstraction for tenant feature cache invalidation.
/// Implementation lives in Infrastructure (FeatureCache).
/// </summary>
public interface IFeatureCache
{
    /// <summary>Invalidate cached features for a specific tenant.</summary>
    void InvalidateTenant(Guid tenantId);

    /// <summary>Invalidate ALL cached tenant features.</summary>
    void InvalidateAll();
}
