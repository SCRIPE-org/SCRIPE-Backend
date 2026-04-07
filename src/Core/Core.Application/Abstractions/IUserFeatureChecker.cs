namespace Core.Application.Abstractions;

/// <summary>
/// User-level feature checker for Tier 2 feature gating.
/// Resolves features through the chain: UserPlanOverride → UserPlan → TenantDefault.
///
/// This is the user-level equivalent of <see cref="IFeatureChecker"/> (which is tenant-level).
///
/// Default implementation (NoOpUserFeatureChecker) returns true/unlimited for all checks,
/// so the system works identically when the user subscription engine is not deployed.
///
/// Merge rules (for users with multiple plans):
///   - Boolean → OR (true wins)
///   - Numeric → MAX (highest wins, -1 = unlimited)
///   - String/Label → First plan wins
/// </summary>
public interface IUserFeatureChecker
{
    /// <summary>
    /// Check if a boolean feature is enabled for a user based on their plan.
    /// Returns true if no user subscription system is deployed (no-op default).
    /// </summary>
    Task<bool> IsEnabledAsync(
        Guid userId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default);

    /// <summary>
    /// Get numeric limit for a user based on their plan.
    /// Returns -1 (unlimited) if not configured.
    /// </summary>
    Task<int> GetLimitAsync(
        Guid userId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default);

    /// <summary>
    /// Full resolution with source tracking. Shows where the value came from
    /// (UserPlanOverride, UserPlan, or TenantDefault).
    /// </summary>
    Task<UserFeatureResolution> ResolveAsync(
        Guid userId,
        Guid tenantId,
        string featureKey,
        CancellationToken ct = default);
}

/// <summary>
/// Resolved feature value with source information.
/// </summary>
public record UserFeatureResolution(
    /// <summary>The resolved value (e.g., "true", "100", "Premium")</summary>
    string Value,
    /// <summary>Where the value came from (UserPlanOverride, UserPlan, TenantDefault)</summary>
    string Source,
    /// <summary>Name of the plan (if resolved from a plan)</summary>
    string? PlanName,
    /// <summary>When the override/plan expires (null = permanent)</summary>
    DateTime? ExpiresAt);

/// <summary>
/// Marker interface for commands that require user-level feature gating.
/// When applied, the UserFeatureCheckBehavior pipeline verifies the feature
/// before executing the handler.
/// </summary>
public interface IRequireUserFeature
{
    /// <summary>
    /// The feature key to check (e.g., "erp.max_invoices_per_month").
    /// </summary>
    string FeatureKey { get; }

    /// <summary>
    /// The type of check to perform.
    /// </summary>
    UserFeatureCheckType CheckType { get; }
}

/// <summary>
/// Type of user-level feature check.
/// </summary>
public enum UserFeatureCheckType
{
    /// <summary>Feature must be boolean "true" (e.g., "erp.free_delivery")</summary>
    BooleanCheck = 0,

    /// <summary>Usage + 1 must be ≤ limit (e.g., "erp.max_invoices_per_month")</summary>
    QuotaIncrement = 1,
}
