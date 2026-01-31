namespace Core.Application.Abstractions;

/// <summary>
/// Service for feature flag management.
/// Determines if features are enabled for the current context.
/// </summary>
public interface IFeatureFlagService
{
    /// <summary>
    /// Check if a feature is enabled globally.
    /// </summary>
    bool IsEnabled(string featureFlag);

    /// <summary>
    /// Check if a feature is enabled for a specific tenant.
    /// </summary>
    bool IsEnabledForTenant(string featureFlag, Guid? tenantId);

    /// <summary>
    /// Check if a feature is enabled for the current user's context.
    /// </summary>
    bool IsEnabledForCurrentUser(string featureFlag);

    /// <summary>
    /// Get all enabled features for the current context.
    /// </summary>
    IReadOnlyList<string> GetEnabledFeatures();
}
