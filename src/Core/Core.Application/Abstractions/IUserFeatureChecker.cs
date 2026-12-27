namespace Core.Application.Abstractions;

/// <summary>
/// Checks feature access for an end-user (Tier 2) based on their active CustomerAccountSubscription.
///
/// This interface lives in Core so Identity module can reference it via DI
/// without creating a dependency on Entitlements.Application.
/// The implementation lives in Entitlements.Infrastructure (replaces the no-op at startup).
/// </summary>
public interface IUserFeatureChecker
{
    /// <summary>
    /// Returns true if the user has a Boolean feature enabled in their active plan.
    /// Returns false if the user has no active subscription, or if the feature is not in their plan.
    /// </summary>
    Task<bool> HasFeatureAsync(
        Guid customerAccountId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the raw value string for a feature in the user's active plan.
    /// Returns null if the user has no active subscription or the feature key is not defined.
    /// </summary>
    Task<string?> GetFeatureValueAsync(
        Guid customerAccountId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the numeric limit for a feature (e.g. max_projects).
    /// Returns -1 for unlimited. Returns 0 if not subscribed or key not found.
    /// </summary>
    Task<int> GetNumericLimitAsync(
        Guid customerAccountId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default
    );
}
