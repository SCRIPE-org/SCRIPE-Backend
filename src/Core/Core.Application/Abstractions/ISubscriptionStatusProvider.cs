namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module interface for querying the current subscription status of a tenant.
/// Defined in Core so Identity can enrich login responses without depending on Entitlements.
///
/// Entitlements.Infrastructure implements this interface.
/// </summary>
public interface ISubscriptionStatusProvider
{
    /// <summary>
    /// Gets the current subscription status and grace period info for a tenant.
    /// Returns null if the tenant has no subscription.
    /// </summary>
    Task<TenantSubscriptionInfo?> GetTenantSubscriptionInfoAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Batch query: gets subscription status for multiple tenants at once.
    /// Returns a dictionary keyed by tenant ID. Tenants without subscriptions are omitted.
    /// </summary>
    Task<Dictionary<Guid, string>> GetBatchSubscriptionStatusAsync(
        IReadOnlyList<Guid> tenantIds,
        CancellationToken ct = default
    );
}

/// <summary>
/// Subscription status information returned to the frontend during login.
/// </summary>
public sealed record TenantSubscriptionInfo(
    /// <summary>Current subscription status (Active, PendingPayment, PastDue, etc.).</summary>
    string Status,

    /// <summary>Edition name the tenant is subscribed to.</summary>
    string? EditionName,

    /// <summary>
    /// Grace period phase when status is PastDue.
    /// Null when status is not PastDue. Values: "Warning", "Reduced", "Fallback", "Expired".
    /// </summary>
    string? GracePhase,

    /// <summary>
    /// When the grace period ends. Null if no grace period.
    /// </summary>
    DateTime? GracePeriodEndsAt,

    /// <summary>
    /// Total grace period days from edition config.
    /// Used by frontend to compute phase percentages.
    /// </summary>
    int GracePeriodDays
);
