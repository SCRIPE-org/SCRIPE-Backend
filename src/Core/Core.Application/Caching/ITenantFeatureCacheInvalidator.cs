namespace Core.Application.Caching;

/// <summary>
/// Post-commit invalidation hook invoked by <see cref="Behaviors.CachingBehavior{TRequest,TResponse}"/>
/// after mutating commands declaring <c>"Features:"</c> prefix invalidations commit their transaction.
/// Implemented by the Entitlements <c>IFeatureCache</c> / <c>FeatureCache</c> singleton.
/// </summary>
public interface ITenantFeatureCacheInvalidator
{
    /// <summary>Invalidate cached features for a specific tenant.</summary>
    void InvalidateTenant(Guid tenantId);

    /// <summary>Invalidate ALL cached tenant features.</summary>
    void InvalidateAll();
}
