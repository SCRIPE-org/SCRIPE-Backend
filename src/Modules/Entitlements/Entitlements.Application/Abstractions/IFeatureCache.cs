using Core.Application.Caching;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Abstraction for tenant feature cache invalidation.
/// Implementation lives in Infrastructure (FeatureCache).
/// </summary>
public interface IFeatureCache : ITenantFeatureCacheInvalidator { }
